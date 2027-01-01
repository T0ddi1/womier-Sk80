namespace SK80.Core;

/// <param name="Hid">Código HID da tecla (0xAF = Fn, que não é remapeável).</param>
/// <param name="Index">Posição da tecla nas tabelas de LED e de remapeamento do firmware.</param>
public sealed record KeyDef(byte Hid, string Label, byte Index, int X, int Y, int W, int H);

public static partial class KeyLayout
{
    public const byte FnHid = 0xAF;

    // Construtor estático explícito: roda depois dos campos dos dois arquivos desta classe.
    static KeyLayout()
    {
        ByIndex = Keys.ToDictionary(k => k.Index);
        ByHid = Keys.ToDictionary(k => k.Hid);
    }

    public static IReadOnlyDictionary<byte, KeyDef> ByIndex { get; }
    public static IReadOnlyDictionary<byte, KeyDef> ByHid { get; }
}
