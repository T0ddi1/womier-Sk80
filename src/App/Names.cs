using SK80.Core;

namespace SK80.App;

static class Names
{
    public static readonly (string Name, byte Hid)[] Keys = BuildKeys();
    public static readonly (string Name, ushort Usage)[] Media =
    [
        ("Tocar / pausar", 0xCD), ("Parar", 0xB7), ("Faixa anterior", 0xB6), ("Próxima faixa", 0xB5),
        ("Aumentar volume", 0xE9), ("Diminuir volume", 0xEA), ("Mudo", 0xE2),
        ("Calculadora", 0x192), ("Este computador", 0x194), ("E-mail", 0x18A), ("Player de mídia", 0x183),
        ("Navegador", 0x223), ("Pesquisar na web", 0x221), ("Favoritos", 0x22A),
        ("Voltar página", 0x224), ("Avançar página", 0x225), ("Atualizar página", 0x227), ("Parar página", 0x226),
    ];
    public static readonly (string Name, MouseAction Action)[] Mouse =
    [
        ("Botão esquerdo", MouseAction.Esquerdo), ("Botão direito", MouseAction.Direito), ("Botão do meio", MouseAction.Meio),
        ("Duplo clique", MouseAction.DuploClique), ("Rolar para cima", MouseAction.RolarCima), ("Rolar para baixo", MouseAction.RolarBaixo),
        ("Botão 4 (voltar)", MouseAction.Botao4), ("Botão 5 (avançar)", MouseAction.Botao5),
    ];
    public static readonly (string Name, Effect Effect)[] Effects =
    [
        ("Cor fixa", Effect.Fixo), ("Respirar", Effect.Respirar), ("Espectro", Effect.Espectro), ("Colorido", Effect.Colorido),
        ("Ondas", Effect.Ondas), ("Rolagem", Effect.Rolagem), ("Ondulante", Effect.Ondulante), ("Fluxo", Effect.Fluxo),
        ("Rotação", Effect.Rotacao), ("Do centro", Effect.DoCentro), ("Pulsar", Effect.Pulsar), ("Inclinado", Effect.Inclinado),
        ("Vai e vem", Effect.VaiEVem), ("Chuva", Effect.Chuva), ("Cintilante", Effect.Cintilante), ("Explosão", Effect.Explosao),
        ("Disparo", Effect.Disparo), ("Tecla acende", Effect.AcendeAoTeclar), ("Tecla apaga", Effect.ApagaAoTeclar),
        ("Desligado", Effect.Desligado),
    ];

    static (string, byte)[] BuildKeys()
    {
        var r = new List<(string, byte)>();
        for (int i = 0; i < 26; i++) r.Add((((char)('A' + i)).ToString(), (byte)(4 + i)));
        for (int i = 0; i < 10; i++) r.Add((((i + 1) % 10).ToString(), (byte)(0x1E + i)));
        for (int i = 0; i < 12; i++) r.Add(($"F{i + 1}", (byte)(0x3A + i)));
        for (int i = 0; i < 12; i++) r.Add(($"F{i + 13}", (byte)(0x68 + i)));
        r.AddRange([("Enter", 0x28), ("Esc", 0x29), ("Backspace", 0x2A), ("Tab", 0x2B), ("Espaço", 0x2C),
            ("-", 0x2D), ("=", 0x2E), ("[", 0x2F), ("]", 0x30), ("\\", 0x31), (";", 0x33), ("'", 0x34), ("`", 0x35),
            (",", 0x36), (".", 0x37), ("/", 0x38), ("Tecla extra (ABNT \\ |)", 0x64), ("Tecla ABNT / ?", 0x87),
            ("Caps Lock", 0x39), ("Print Screen", 0x46), ("Scroll Lock", 0x47), ("Pause", 0x48),
            ("Insert", 0x49), ("Home", 0x4A), ("Page Up", 0x4B), ("Delete", 0x4C), ("End", 0x4D), ("Page Down", 0x4E),
            ("Seta →", 0x4F), ("Seta ←", 0x50), ("Seta ↓", 0x51), ("Seta ↑", 0x52), ("Menu", 0x65),
            ("Num Lock", 0x53), ("Num /", 0x54), ("Num *", 0x55), ("Num -", 0x56), ("Num +", 0x57), ("Num Enter", 0x58), ("Num .", 0x63)]);
        for (int i = 0; i < 10; i++) r.Add(($"Num {(i + 1) % 10}", (byte)(0x59 + i)));
        r.AddRange([("Ctrl esquerdo", 0xE0), ("Shift esquerdo", 0xE1), ("Alt esquerdo", 0xE2), ("Win esquerdo", 0xE3),
            ("Ctrl direito", 0xE4), ("Shift direito", 0xE5), ("Alt direito", 0xE6), ("Win direito", 0xE7)]);
        return [.. r];
    }

    public static string Key(byte hid) => Keys.FirstOrDefault(k => k.Hid == hid).Name is { } n ? L.Cap(n) : $"0x{hid:X2}";

    public static string Describe(KeyAction a)
    {
        switch (a.A)
        {
            case 0: return "";
            case 1: return L.T(Mouse.First(m => KeyAction.Mouse(m.Action) == a).Name);
            case 3: return L.T(Media.FirstOrDefault(m => m.Usage == (a.B | a.C << 8)).Name ?? "Mídia");
            case 5: return L.T("Desativada");
            case 6: return a.B < Store.Current.Macros.Count ? Store.Current.Macros[a.B].Name : "Macro";
            default:
                var parts = new List<string>();
                var mods = (Mods)a.B;
                if ((mods & (Mods.LCtrl | Mods.RCtrl)) != 0) parts.Add("Ctrl");
                if ((mods & (Mods.LShift | Mods.RShift)) != 0) parts.Add("Shift");
                if ((mods & (Mods.LAlt | Mods.RAlt)) != 0) parts.Add("Alt");
                if ((mods & (Mods.LWin | Mods.RWin)) != 0) parts.Add("Win");
                if (a.C != 0) parts.Add(Key(a.C));
                return string.Join("+", parts);
        }
    }

    /// <summary>Verbo e alvo de um passo de macro.</summary>
    public static (string Verb, string What) Describe(MacroEvent e) => e.Kind switch
    {
        MacroEventKind.KeyDown => (L.T("Aperta"), Key(e.Code)),
        MacroEventKind.KeyUp => (L.T("Solta"), Key(e.Code)),
        MacroEventKind.MouseDown => (L.T("Aperta"), Button(e.Code)),
        _ => (L.T("Solta"), Button(e.Code)),
    };

    static string Button(byte c) => L.T(c switch { 1 => "Botão esquerdo", 2 => "Botão direito", _ => "Botão do meio" });

    /// <summary>Converte a tecla do Windows em código HID. Zero se não houver equivalente.</summary>
    public static byte FromVirtualKey(int vk) => vk switch
    {
        >= 0x41 and <= 0x5A => (byte)(vk - 0x3D),
        >= 0x31 and <= 0x39 => (byte)(vk - 0x13),
        0x30 => 0x27,
        >= 0x70 and <= 0x7B => (byte)(vk - 0x70 + 0x3A),
        >= 0x7C and <= 0x87 => (byte)(vk - 0x7C + 0x68),
        >= 0x61 and <= 0x69 => (byte)(vk - 0x61 + 0x59),
        0x60 => 0x62, 0x6E => 0x63, 0x6F => 0x54, 0x6A => 0x55, 0x6D => 0x56, 0x6B => 0x57,
        0x0D => 0x28, 0x1B => 0x29, 0x08 => 0x2A, 0x09 => 0x2B, 0x20 => 0x2C,
        0xBD => 0x2D, 0xBB => 0x2E, 0x14 => 0x39, 0x2C => 0x46, 0x91 => 0x47, 0x13 => 0x48,
        0x2D => 0x49, 0x24 => 0x4A, 0x21 => 0x4B, 0x2E => 0x4C, 0x23 => 0x4D, 0x22 => 0x4E,
        0x27 => 0x4F, 0x25 => 0x50, 0x28 => 0x51, 0x26 => 0x52, 0x90 => 0x53, 0x5D => 0x65,
        0xA2 => 0xE0, 0xA0 => 0xE1, 0xA4 => 0xE2, 0x5B => 0xE3, 0xA3 => 0xE4, 0xA1 => 0xE5, 0xA5 => 0xE6, 0x5C => 0xE7,
        _ => 0,
    };

    /// <summary>Teclas de pontuação mudam de código conforme o idioma; a posição física (scan code) não muda.</summary>
    public static byte FromScanCode(int scan) => scan switch
    {
        0x1A => 0x2F, 0x1B => 0x30, 0x2B => 0x31, 0x27 => 0x33, 0x28 => 0x34, 0x29 => 0x35,
        0x33 => 0x36, 0x34 => 0x37, 0x35 => 0x38, 0x56 => 0x64, 0x73 => 0x87, 0x0C => 0x2D, 0x0D => 0x2E,
        _ => 0,
    };
}
