namespace SK80.Core;

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static readonly Rgb Black = new(0, 0, 0);
    public string Hex => $"#{R:X2}{G:X2}{B:X2}";
}

public enum Effect : byte
{
    Desligado = 0, Fixo = 1, AcendeAoTeclar = 2, ApagaAoTeclar = 3, Cintilante = 4, Chuva = 5,
    Colorido = 6, Respirar = 7, Espectro = 8, DoCentro = 9, Rolagem = 10, Ondulante = 11,
    Rotacao = 12, Explosao = 13, Disparo = 14, Ondas = 15, Fluxo = 16, Pulsar = 17,
    Inclinado = 18, VaiEVem = 19,
    /// <summary>Usa as cores por tecla gravadas no teclado.</summary>
    PorTecla = 0x80,
}

/// <param name="Brightness">0 a 5.</param>
/// <param name="Speed">0 a 5.</param>
/// <param name="Direction">0 a 3, usado só por alguns efeitos.</param>
public sealed record Lighting(Effect Effect, Rgb Color, bool RandomColor, int Brightness, int Speed, int Direction);

public sealed record KeyboardSettings(
    bool GameMode, bool BlockAltTab, bool BlockAltF4, bool BlockWin,
    bool FnToggles, int SleepOption, int ResponseTime);

[Flags]
public enum Mods : byte
{
    None = 0, LCtrl = 1, LShift = 2, LAlt = 4, LWin = 8, RCtrl = 16, RShift = 32, RAlt = 64, RWin = 128,
}

public enum MouseAction { Esquerdo, Meio, Direito, DuploClique, RolarCima, RolarBaixo, Botao4, Botao5 }
public enum MacroMode : byte { UmaVez = 0, Repetir = 1, AteTeclarDeNovo = 2 }

/// <summary>O que uma tecla faz. Cada ação ocupa 4 bytes na tabela do firmware.</summary>
public readonly record struct KeyAction(byte A, byte B, byte C, byte D)
{
    public static readonly KeyAction Default = new(0, 0, 0, 0);
    public static readonly KeyAction Disabled = new(5, 3, 0, 0);

    public static KeyAction Key(byte hid, Mods mods = Mods.None)
    {
        // Os modificadores (0xE0 a 0xE7) vão no campo de bits, não no de tecla.
        if (hid is >= 0xE0 and <= 0xE7) { mods |= (Mods)(1 << (hid - 0xE0)); hid = 0; }
        return new(2, (byte)mods, hid, 0);
    }

    public static KeyAction Media(ushort usage) => new(3, (byte)usage, (byte)(usage >> 8), 0);

    public static KeyAction Mouse(MouseAction a) => a switch
    {
        MouseAction.Esquerdo => new(1, 1, 1, 0),
        MouseAction.Direito => new(1, 1, 2, 0),
        MouseAction.DuploClique => new(1, 1, 3, 0),
        MouseAction.Meio => new(1, 1, 4, 0),
        MouseAction.Botao4 => new(1, 1, 8, 0),
        MouseAction.Botao5 => new(1, 1, 16, 0),
        MouseAction.RolarCima => new(1, 3, 1, 0),
        MouseAction.RolarBaixo => new(1, 3, 0xFF, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(a)),
    };

    public static KeyAction Macro(int index, MacroMode mode, int times) =>
        new(6, (byte)index, (byte)mode, (byte)(mode == MacroMode.Repetir ? Math.Clamp(times, 1, 255) : 0));
}

public enum MacroEventKind { KeyDown, KeyUp, MouseDown, MouseUp }

/// <param name="Code">Código HID da tecla, ou botão do mouse (1 esquerdo, 2 direito, 4 meio).</param>
/// <param name="DelayAfterMs">Pausa depois deste evento.</param>
public sealed record MacroEvent(MacroEventKind Kind, byte Code, int DelayAfterMs);
