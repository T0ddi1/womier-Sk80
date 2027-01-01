using System.Diagnostics;

namespace SK80.Core;

/// <summary>Conversas completas com o teclado: abrir sessão, mandar dados, encerrar.</summary>
public sealed class Keyboard(ITransport t) : IDisposable
{
    const byte Begin = 0x18, End = 0x02, Apply = 0xF0;
    const int Pause = 35, FastPause = 5;

    /// <summary>Com o programa original aberto, os dois disputam o mesmo canal e as respostas se misturam.</summary>
    public static bool OriginalDriverRunning()
    {
        var ps = Process.GetProcessesByName("DeviceDriver");
        foreach (var p in ps) p.Dispose();
        return ps.Length > 0;
    }

    public static Keyboard Open()
    {
        if (OriginalDriverRunning())
            throw new KeyboardException("Feche o programa original da Womier (DeviceDriver) antes de continuar. Os dois não podem usar o teclado ao mesmo tempo.");
        return new Keyboard(HidTransport.Open());
    }

    /// <summary>Etapas enviadas que o teclado não confirmou.</summary>
    public int Unconfirmed { get; private set; }

    bool Exchange(byte[] packet, int pause = Pause)
    {
        if (TryExchange(packet, pause)) return true;
        Unconfirmed++;
        return false;
    }

    bool TryExchange(byte[] packet, int pause)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            t.Sleep(pause);
            t.SetFeature(packet);
            t.Sleep(pause);
            var r = t.GetFeature();
            if (r[3] == 1) return true;
            if (r[3] != 0xFF) return false; // 0xFF = ocupado, vale repetir
        }
        return false;
    }

    void Send(byte[] data, int pause = Pause)
    {
        for (int o = 0; o < data.Length; o += 64)
        {
            t.SetFeature(data.AsSpan(o, 64));
            t.Sleep(pause);
        }
    }

    void Start()
    {
        if (!Exchange(Packets.Command(Begin)))
            throw new KeyboardException("O teclado não confirmou o início da gravação. Nada foi alterado.");
    }

    public void SetLighting(Lighting l)
    {
        Start();
        Exchange(Packets.Command(0x13, arg8: 1));
        Send(Packets.Lighting(l));
        Exchange(Packets.Command(End));
        Exchange(Packets.Command(Apply));
    }

    public void SaveColors(IReadOnlyDictionary<byte, Rgb> colors, int brightness)
    {
        var data = Packets.StoredColors(colors);
        Start();
        Exchange(Packets.Command(0x23, arg8: 9));
        Send(data);
        Exchange(Packets.Command(End));
        Exchange(Packets.Command(Apply));
        SetLighting(new(Effect.PorTecla, Rgb.Black, false, brightness, 5, 0));
    }

    /// <summary>Mostra cores sem gravar. O programa original reenvia sem parar enquanto usa este modo.</summary>
    public bool ShowColors(IReadOnlyDictionary<byte, Rgb> colors)
    {
        if (!Exchange(Packets.Command(0x20, arg8: 8), FastPause)) return false;
        Send(Packets.LiveColors(colors), 2);
        return Exchange(Packets.Command(End), FastPause);
    }

    /// <summary>Lê as cores que os LEDs mostram agora. Não altera nada.</summary>
    public Dictionary<byte, Rgb> ReadColors()
    {
        if (!Exchange(Packets.Command(0xF5, arg8: 9), 10))
            throw new KeyboardException("O teclado não liberou a leitura das cores.");
        var data = new byte[9 * 64];
        for (int i = 0; i < 9; i++)
        {
            t.Sleep(3);
            t.GetFeature().CopyTo(data, i * 64);
        }
        Exchange(Packets.Command(End), 10);
        return Packets.ParseColors(data);
    }

    public void SetKeyMap(IReadOnlyDictionary<byte, KeyAction> normal, IReadOnlyDictionary<byte, KeyAction> fn)
    {
        var layers = new[] { ((byte)0x11, Packets.KeyMap(normal)), ((byte)0x27, Packets.KeyMap(fn)) };
        foreach (var (command, data) in layers)
        {
            Start();
            Exchange(Packets.Command(command, arg8: 9));
            Send(data);
            Exchange(Packets.Command(End));
            Exchange(Packets.Command(Apply));
        }
    }

    public void SetMacros(IReadOnlyList<IReadOnlyList<MacroEvent>> macros)
    {
        var (data, declared) = Packets.Macros(macros);
        if (!Exchange(Packets.Command(0x19)))
            throw new KeyboardException("O teclado não confirmou o início da gravação das macros. Nada foi alterado.");
        Exchange(Packets.Command(0x15, arg8: declared));
        t.Sleep(30);
        Send(data);
        t.Sleep(30);
        Exchange(Packets.Command(End));
    }

    public void SetSettings(KeyboardSettings s)
    {
        Start();
        Exchange(Packets.Command(0x17, arg2: 1, arg8: 1));
        Exchange(Packets.Settings(s));
        Exchange(Packets.Command(End));
    }

    public void SyncClock(DateTime now, int slot = 1)
    {
        Start();
        Exchange(Packets.Command(0x28, arg8: 1), 10);
        Exchange(Packets.Clock(now, slot), 10);
        Exchange(Packets.Command(End), 10);
    }

    /// <summary>Grava a animação da telinha. O cancelamento só vale antes do primeiro bloco.</summary>
    public void UploadScreen(byte[] data, int slot = 1, IProgress<double>? progress = null, CancellationToken cancel = default)
    {
        int blocks = data.Length / Packets.ScreenBlock;
        cancel.ThrowIfCancellationRequested();
        Start();
        Exchange(Packets.Command(0x72, arg2: (byte)slot, arg8: blocks));
        int missed = 0;
        for (int b = 0; b < blocks; b++)
        {
            t.WriteScreen(data.AsSpan(b * Packets.ScreenBlock, Packets.ScreenBlock));
            // O driver original ignora confirmações perdidas; muitas seguidas indicam que a tela parou.
            if (t.WaitScreenAck(300)) missed = 0; else { missed++; Unconfirmed++; }
            if (missed >= 10) throw new KeyboardException("A tela parou de confirmar os dados. Reconecte o cabo e envie de novo.");
            progress?.Report((b + 1) / (double)blocks);
        }
        Exchange(Packets.Command(End));
    }

    public void Dispose() => t.Dispose();
}
