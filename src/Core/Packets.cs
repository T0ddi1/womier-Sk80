namespace SK80.Core;

/// <summary>
/// Monta os bytes que o firmware espera. Nada aqui toca no USB, então tudo pode ser testado.
/// Formatos obtidos por engenharia reversa; veja PROTOCOLO.md.
/// </summary>
public static class Packets
{
    public const int ScreenWidth = 160, ScreenHeight = 96, MaxFrames = 255;
    public const int FrameBytes = ScreenWidth * ScreenHeight * 2;
    public const int ScreenHeader = 256, ScreenBlock = 4096;
    public const int MaxDelayMs = 510;

    public static byte[] Command(byte id, byte arg2 = 0, int arg8 = 0)
    {
        var p = new byte[64];
        p[0] = 4; p[1] = id; p[2] = arg2;
        p[8] = (byte)arg8; p[9] = (byte)(arg8 >> 8);
        return p;
    }

    static void Mark(byte[] data, int offset) { data[offset] = 0xAA; data[offset + 1] = 0x55; }

    public static byte[] Lighting(Lighting l)
    {
        var p = new byte[64];
        p[0] = (byte)l.Effect;
        p[1] = l.Color.R; p[2] = l.Color.G; p[3] = l.Color.B;
        p[8] = (byte)(l.RandomColor ? 1 : 0);
        p[9] = (byte)Math.Clamp(l.Brightness, 0, 5);
        p[10] = (byte)Math.Clamp(l.Speed, 0, 5);
        p[11] = (byte)Math.Clamp(l.Direction, 0, 3);
        Mark(p, 14);
        return p;
    }

    public static byte[] Clock(DateTime t, int slot)
    {
        var p = new byte[64];
        p[1] = (byte)slot; p[2] = 0x5A;
        p[3] = (byte)(t.Year % 2000); p[4] = (byte)t.Month; p[5] = (byte)t.Day;
        p[6] = (byte)t.Hour; p[7] = (byte)t.Minute; p[8] = (byte)t.Second;
        Mark(p, 62);
        return p;
    }

    public static byte[] Settings(KeyboardSettings s)
    {
        var p = new byte[64];
        if (s.GameMode)
        {
            p[1] = 1;
            p[2] = (byte)(s.BlockAltTab ? 1 : 0);
            p[3] = (byte)(s.BlockAltF4 ? 1 : 0);
            p[4] = (byte)(s.BlockWin ? 1 : 0);
        }
        p[5] = (byte)(s.FnToggles ? 1 : 0);
        p[6] = (byte)Math.Clamp(s.SleepOption, 0, 3);
        p[8] = (byte)Math.Clamp(s.ResponseTime, 1, 5);
        Mark(p, 62);
        return p;
    }

    /// <summary>Cores gravadas: 9 pacotes, cada LED na posição índice × 4.</summary>
    public static byte[] StoredColors(IReadOnlyDictionary<byte, Rgb> colors)
    {
        var d = new byte[9 * 64];
        foreach (var (i, c) in colors)
        {
            CheckIndex(i);
            d[i * 4] = i; d[i * 4 + 1] = c.R; d[i * 4 + 2] = c.G; d[i * 4 + 3] = c.B;
        }
        Mark(d, 574);
        return d;
    }

    /// <summary>Cores ao vivo: 8 pacotes, LEDs em sequência. Não grava na memória do teclado.</summary>
    public static byte[] LiveColors(IReadOnlyDictionary<byte, Rgb> colors)
    {
        if (colors.Count > 128) throw new ArgumentException("LEDs demais.");
        var d = new byte[8 * 64];
        int o = 0;
        foreach (var (i, c) in colors)
        {
            d[o++] = i; d[o++] = c.R; d[o++] = c.G; d[o++] = c.B;
        }
        return d;
    }

    public static Dictionary<byte, Rgb> ParseColors(ReadOnlySpan<byte> data)
    {
        var r = new Dictionary<byte, Rgb>();
        foreach (var k in KeyLayout.Keys)
        {
            int o = k.Index * 4;
            if (o + 3 < data.Length) r[k.Index] = new(data[o + 1], data[o + 2], data[o + 3]);
        }
        return r;
    }

    /// <summary>Tabela de teclas. O driver original envia um décimo pacote vazio; aqui também.</summary>
    public static byte[] KeyMap(IReadOnlyDictionary<byte, KeyAction> actions)
    {
        var d = new byte[10 * 64];
        foreach (var (i, a) in actions)
        {
            CheckIndex(i);
            d[i * 4] = a.A; d[i * 4 + 1] = a.B; d[i * 4 + 2] = a.C; d[i * 4 + 3] = a.D;
        }
        Mark(d, 574);
        return d;
    }

    public const int MacroAreaBytes = 0xE00, MaxMacros = 100;

    /// <returns>Os dados e a quantidade de pacotes a declarar no comando.</returns>
    public static (byte[] data, int declared) Macros(IReadOnlyList<IReadOnlyList<MacroEvent>> macros)
    {
        if (macros.Count > MaxMacros) throw new KeyboardException($"O teclado guarda no máximo {MaxMacros} macros.");
        var d = new byte[MacroAreaBytes];
        int pos = MaxMacros * 4;
        for (int m = 0; m < macros.Count; m++)
        {
            if (macros[m].Count == 0)
            {
                d.AsSpan(m * 4, 4).Fill(0xFF);
                continue;
            }
            var entries = MacroEntries(macros[m]);
            int next = pos + 8 + entries.Count * 4;
            if (PacketsFor(next) * 64 + 64 > d.Length)
                throw new KeyboardException("As macros não cabem na memória do teclado. Apague alguma ou encurte a gravação.");
            d[m * 4] = (byte)pos; d[m * 4 + 1] = (byte)(pos >> 8);
            d[pos] = (byte)entries.Count; d[pos + 1] = (byte)(entries.Count >> 8);
            for (int e = 0; e < entries.Count; e++) entries[e].CopyTo(d, pos + 8 + e * 4);
            pos = next;
        }
        int n = PacketsFor(pos);
        Mark(d, n * 64 - 2);
        return (d[..((n + 1) * 64)], n);
    }

    static int PacketsFor(int length) => length / 64 + (length % 64 == 0 ? 1 : 2);

    static List<byte[]> MacroEntries(IReadOnlyList<MacroEvent> events)
    {
        var r = new List<byte[]>();
        for (int i = 0; i < events.Count; i++)
        {
            var e = events[i];
            byte flag = e.Kind switch
            {
                MacroEventKind.KeyDown => 0xB0, MacroEventKind.KeyUp => 0x30,
                MacroEventKind.MouseDown => 0x90, _ => 0x10,
            };
            r.Add([0, 0, e.Code, flag]);
            // O firmware precisa de uma pausa entre dois eventos; 10 ms é o mínimo do driver original.
            bool last = i == events.Count - 1;
            int delay = Math.Clamp(e.DelayAfterMs, last ? 0 : 10, ushort.MaxValue);
            if (delay > 0) r.Add([(byte)delay, (byte)(delay >> 8), 0, 0x50]);
        }
        return r;
    }

    /// <param name="frames">Pixels BGRA de 160×96, 4 bytes por pixel.</param>
    public static byte[] Screen(IReadOnlyList<(byte[] bgra, int delayMs)> frames)
    {
        if (frames.Count is 0 or > MaxFrames) throw new KeyboardException($"A tela aceita de 1 a {MaxFrames} quadros.");
        int length = ScreenHeader + frames.Count * FrameBytes;
        var d = new byte[(length + ScreenBlock - 1) / ScreenBlock * ScreenBlock];
        d.AsSpan().Fill(0xFF);
        d[0] = (byte)frames.Count;
        for (int f = 0; f < frames.Count; f++)
        {
            var (px, delay) = frames[f];
            if (px.Length != ScreenWidth * ScreenHeight * 4) throw new ArgumentException("Quadro com tamanho errado.");
            d[1 + f] = (byte)Math.Clamp(delay / 2, 1, 255);
            int o = ScreenHeader + f * FrameBytes;
            for (int i = 0; i < px.Length; i += 4, o += 2)
            {
                int v = (px[i + 2] >> 3 << 11) | (px[i + 1] >> 2 << 5) | (px[i] >> 3);
                d[o] = (byte)v; d[o + 1] = (byte)(v >> 8);
            }
        }
        return d;
    }

    static void CheckIndex(byte i)
    {
        if (i >= 143) throw new ArgumentOutOfRangeException(nameof(i));
    }
}
