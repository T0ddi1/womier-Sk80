using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SK80.Core;

/// <summary>Os dois canais USB do teclado. Os tamanhos não incluem o report ID.</summary>
public interface ITransport : IDisposable
{
    void SetFeature(ReadOnlySpan<byte> packet64);
    byte[] GetFeature();
    void WriteScreen(ReadOnlySpan<byte> block4096);
    /// <summary>Espera a confirmação de um bloco da tela. False se não veio a tempo.</summary>
    bool WaitScreenAck(int timeoutMs);
    void Sleep(int ms);
}

public sealed class KeyboardException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Acesso HID direto pelo Windows, sem driver nem biblioteca externa.</summary>
public sealed class HidTransport : ITransport
{
    public const ushort VendorId = 0x05AC, ProductId = 0x024F;
    const ushort ControlPage = 0xFF13, ScreenPage = 0xFF68;

    readonly SafeFileHandle _control;
    readonly SafeFileHandle _screen;
    readonly FileStream _screenStream;
    Task<int>? _pendingAck;
    readonly byte[] _ackBuffer = new byte[65];

    HidTransport(SafeFileHandle control, SafeFileHandle screen)
    {
        _control = control;
        _screen = screen;
        _screenStream = new FileStream(screen, FileAccess.ReadWrite, 0, isAsync: true);
    }

    public static bool IsPresent() => Find().control is not null;

    public static HidTransport Open()
    {
        var (control, screen) = Find();
        if (control is null || screen is null)
            throw new KeyboardException("Teclado não encontrado. Conecte o SK80 pelo cabo USB, com a chave no modo cabo.");
        var c = OpenPath(control, overlapped: false);
        try { return new HidTransport(c, OpenPath(screen, overlapped: true)); }
        catch { c.Dispose(); throw; }
    }

    static SafeFileHandle OpenPath(string path, bool overlapped)
    {
        var h = CreateFile(path, 0xC0000000, 3, 0, 3, overlapped ? 0x40000000u : 0, 0);
        if (h.IsInvalid)
            throw new KeyboardException("O Windows não deixou abrir o teclado.", new Win32Exception());
        return h;
    }

    static (string? control, string? screen) Find()
    {
        string? control = null, screen = null;
        HidD_GetHidGuid(out var guid);
        foreach (var path in InterfacePaths(guid))
        {
            if (!path.Contains("vid_05ac&pid_024f", StringComparison.OrdinalIgnoreCase)) continue;
            using var h = CreateFile(path, 0, 3, 0, 3, 0, 0); // acesso 0: só consulta
            if (h.IsInvalid || !HidD_GetPreparsedData(h, out var data)) continue;
            try
            {
                if (HidP_GetCaps(data, out var caps) != 0x00110000) continue;
                if (caps.UsagePage == ControlPage && caps.FeatureLength == 65) control = path;
                if (caps.UsagePage == ScreenPage && caps.OutputLength == 4097) screen = path;
            }
            finally { HidD_FreePreparsedData(data); }
        }
        return (control, screen);
    }

    static string[] InterfacePaths(Guid guid)
    {
        if (CM_Get_Device_Interface_List_Size(out int len, ref guid, null, 0) != 0 || len <= 1) return [];
        var buf = new char[len];
        return CM_Get_Device_Interface_List(ref guid, null, buf, len, 0) != 0
            ? [] : new string(buf).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    public void SetFeature(ReadOnlySpan<byte> packet)
    {
        if (packet.Length != 64) throw new ArgumentException("O pacote precisa ter 64 bytes.");
        var buf = new byte[65];
        packet.CopyTo(buf.AsSpan(1));
        if (!HidD_SetFeature(_control, buf, 65))
            throw new KeyboardException("O teclado não aceitou o comando.", new Win32Exception());
    }

    public byte[] GetFeature()
    {
        var buf = new byte[65];
        if (!HidD_GetFeature(_control, buf, 65))
            throw new KeyboardException("O teclado não respondeu.", new Win32Exception());
        return buf[1..];
    }

    public void WriteScreen(ReadOnlySpan<byte> block)
    {
        if (block.Length != 4096) throw new ArgumentException("O bloco precisa ter 4096 bytes.");
        var buf = new byte[4097];
        block.CopyTo(buf.AsSpan(1));
        // A leitura já fica armada antes da escrita, para não perder uma confirmação rápida.
        _pendingAck ??= _screenStream.ReadAsync(_ackBuffer, 0, 65);
        try
        {
            if (!_screenStream.WriteAsync(buf, 0, buf.Length).Wait(5000))
                throw new KeyboardException("A tela parou de responder durante o envio.");
        }
        catch (AggregateException e) { throw new KeyboardException("Falha ao enviar a imagem.", e.InnerException); }
    }

    public bool WaitScreenAck(int timeoutMs)
    {
        if (_pendingAck is null) return false;
        try
        {
            if (!_pendingAck.Wait(timeoutMs)) return false;
        }
        catch (AggregateException e) { _pendingAck = null; throw new KeyboardException("A conexão com a tela caiu.", e.InnerException); }
        _pendingAck = null;
        return true;
    }

    public void Sleep(int ms) => Thread.Sleep(ms);

    public void Dispose()
    {
        if (_pendingAck is not null)
        {
            CancelIoEx(_screen, 0);
            try { _pendingAck.Wait(500); } catch (AggregateException) { /* leitura cancelada */ }
        }
        _screenStream.Dispose();
        _screen.Dispose();
        _control.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    unsafe struct HidCaps
    {
        public ushort Usage, UsagePage, InputLength, OutputLength, FeatureLength;
        public fixed ushort Reserved[17];
        public fixed ushort Counts[10];
    }

    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out nint data);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(nint data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(nint data, out HidCaps caps);
    [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] buf, int len);
    [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buf, int len);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, nint sec, uint disp, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool CancelIoEx(SafeFileHandle h, nint overlapped);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_List_SizeW", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_Size(out int len, ref Guid guid, string? id, int flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_ListW", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List(ref Guid guid, string? id, char[] buf, int len, int flags);
}
