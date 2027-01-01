using SK80.Core;

int failed = 0, passed = 0;
void Check(string name, bool ok) { if (ok) passed++; else { failed++; Console.WriteLine("FALHOU: " + name); } }
void Eq(string name, ReadOnlySpan<byte> got, string hex)
{
    var g = Convert.ToHexString(got);
    Check($"{name}\n   veio     {g}\n   esperado {hex}", g == hex.Replace(" ", "").ToUpperInvariant());
}
bool Throws(Action a) { try { a(); return false; } catch (KeyboardException) { return true; } }

// Iluminação: 04 18, 04 13, dados, 04 02, 04 F0 (função 0x42CFD0 do original)
{
    var f = new Fake(); new Keyboard(f).SetLighting(new(Effect.Respirar, new(10, 20, 30), true, 5, 3, 2));
    Check("luz: sequência", f.Features.Count == 5);
    Eq("luz: início", f.Features[0].AsSpan(0, 10), "0418 0000 0000 0000 0000");
    Eq("luz: comando", f.Features[1].AsSpan(0, 10), "0413 0000 0000 0000 0100");
    Eq("luz: dados", f.Features[2].AsSpan(0, 16), "07 0A141E 00000000 01 05 03 02 0000 AA55");
    Eq("luz: fim", f.Features[3].AsSpan(0, 2), "0402");
    Eq("luz: aplicar", f.Features[4].AsSpan(0, 2), "04F0");
}
// Relógio (0x437870)
{
    var f = new Fake(); new Keyboard(f).SyncClock(new DateTime(2027, 1, 2, 13, 45, 59));
    Eq("relógio: comando", f.Features[1].AsSpan(0, 9), "0428 0000 0000 0000 01");
    Eq("relógio: dados", f.Features[2].AsSpan(0, 10), "00 01 5A 1B 01 02 0D 2D 3B 00");
    Eq("relógio: marca", f.Features[2].AsSpan(62, 2), "AA55");
}
// Ajustes (0x436860)
{
    var f = new Fake(); new Keyboard(f).SetSettings(new(true, false, true, true, true, 3, 2));
    Eq("ajustes: comando", f.Features[1].AsSpan(0, 9), "0417 01 0000000000 01");
    Eq("ajustes: dados", f.Features[2].AsSpan(0, 10), "00 01 00 01 01 01 03 00 02 00");
    Eq("bloqueios só no modo jogo", Packets.Settings(new(false, true, true, true, false, 0, 1)).AsSpan(0, 9), "00 00 00 00 00 00 00 00 01");
}
// Cores por tecla (0x42D180)
{
    var f = new Fake(); new Keyboard(f).SaveColors(new Dictionary<byte, Rgb> { [1] = new(1, 2, 3), [121] = new(4, 5, 6) }, 4);
    Eq("cores: comando", f.Features[1].AsSpan(0, 9), "0423 0000 0000 0000 09");
    Check("cores: 9 pacotes + 2 sessões", f.Features.Count == 2 + 9 + 2 + 5);
    Eq("cores: tecla 1", f.Features[2].AsSpan(0, 8), "00000000 01010203");
    Eq("cores: tecla 121", f.Features[2 + 7].AsSpan(36, 4), "79040506");
    Eq("cores: marca", f.Features[10].AsSpan(62, 2), "AA55");
    Eq("cores: ativa o modo por tecla", f.Features[15].AsSpan(0, 12), "80 000000 00000000 00 04 05 00");
}
// Ao vivo (0x427970) e leitura (0x42D6A0)
{
    var f = new Fake(); new Keyboard(f).ShowColors(KeyLayout.Keys.ToDictionary(k => k.Index, _ => new Rgb(9, 8, 7)));
    Check("ao vivo: 1 + 8 + 1 pacotes", f.Features.Count == 10);
    Eq("ao vivo: comando", f.Features[0].AsSpan(0, 9), "0420 0000 0000 0000 08");
    Eq("ao vivo: dados", f.Features[1].AsSpan(0, 8), "01090807 02090807");

    f = new Fake();
    for (int i = 0; i < 9; i++) f.Replies.Enqueue(Enumerable.Range(0, 64).Select(x => (byte)(x % 4 == 0 ? i * 16 + x / 4 : 40 + x % 4)).ToArray());
    var c = new Keyboard(f).ReadColors();
    Eq("leitura: comando", f.Features[0].AsSpan(0, 9), "04F5 0000 0000 0000 09");
    Check("leitura: 81 teclas", c.Count == 81 && c[121] == new Rgb(41, 42, 43));
}
// Teclas (0x4163D0, 0x416BB0)
{
    var f = new Fake();
    new Keyboard(f).SetKeyMap(new Dictionary<byte, KeyAction> { [55] = KeyAction.Key(0xE0) }, new Dictionary<byte, KeyAction> { [2] = KeyAction.Media(0x0192) });
    Check("teclas: 2 sessões de 14", f.Features.Count == 28);
    Eq("teclas: comando", f.Features[1].AsSpan(0, 9), "0411 0000 0000 0000 09");
    Eq("teclas: Caps vira Ctrl", f.Features[2 + 3].AsSpan(28, 4), "02010000");
    Eq("teclas: marca", f.Features[10].AsSpan(62, 2), "AA55");
    Eq("Fn: comando", f.Features[15].AsSpan(0, 9), "0427 0000 0000 0000 09");
    Eq("Fn: calculadora", f.Features[16].AsSpan(8, 4), "03920100");
    byte[] B(KeyAction a) => [a.A, a.B, a.C, a.D];
    Eq("Win+D", B(KeyAction.Key(0x07, Mods.LWin)), "02080700");
    Eq("roda para baixo", B(KeyAction.Mouse(MouseAction.RolarBaixo)), "0103FF00");
    Eq("botão direito", B(KeyAction.Mouse(MouseAction.Direito)), "01010200");
    Eq("macro 3, 7 vezes", B(KeyAction.Macro(3, MacroMode.Repetir, 7)), "06030107");
    Eq("desativada", B(KeyAction.Disabled), "05030000");
}
// Macros (0x42F6E0)
{
    MacroEvent[] a = [new(MacroEventKind.KeyDown, 4, 300), new(MacroEventKind.KeyUp, 4, 0), new(MacroEventKind.MouseDown, 2, 0)];
    var (d, n) = Packets.Macros([a, [], a]);
    Eq("macro: tabela", d.AsSpan(0, 16), "90010000 FFFFFFFF AC010000 00000000");
    Eq("macro: conteúdo", d.AsSpan(400, 28), "0500000000000000 000004B0 2C010050 00000430 0A000050 00000290");
    Check("macro: pacotes", n == 456 / 64 + 2 && d.Length == (n + 1) * 64);
    Eq("macro: marca", d.AsSpan(n * 64 - 2, 2), "AA55");
    var f = new Fake(); new Keyboard(f).SetMacros([a]);
    Eq("macro: começa com 04 19", f.Features[0].AsSpan(0, 2), "0419");
    Eq("macro: 04 15", f.Features[1].AsSpan(0, 2), "0415");
    Check("macro: recusa se não cabe", Throws(() => Packets.Macros([Enumerable.Repeat(new MacroEvent(MacroEventKind.KeyDown, 4, 10), 500).ToArray()])));
}
// Telinha (0x4234D0)
{
    byte[] Solid(byte r, byte g, byte b) { var p = new byte[160 * 96 * 4]; for (int i = 0; i < p.Length; i += 4) { p[i] = b; p[i + 1] = g; p[i + 2] = r; p[i + 3] = 255; } return p; }
    var d = Packets.Screen([(Solid(255, 0, 0), 80), (Solid(0, 0, 255), 9999), (Solid(0, 255, 0), 0)]);
    Eq("tela: cabeçalho", d.AsSpan(0, 5), "03 28 FF 01 FF");
    Eq("tela: vermelho", d.AsSpan(256, 2), "00F8");
    Eq("tela: azul", d.AsSpan(256 + 0x7800, 2), "1F00");
    Eq("tela: verde", d.AsSpan(256 + 2 * 0x7800, 2), "E007");
    Check("tela: blocos inteiros", d.Length == 23 * 4096 && d[^1] == 0xFF);
    var f = new Fake(); new Keyboard(f).UploadScreen(d);
    Eq("tela: comando", f.Features[1].AsSpan(0, 10), "0472 01 0000000000 1700");
    Check("tela: dados intactos", f.Screen.SelectMany(x => x).SequenceEqual(d));
    Eq("tela: fim", f.Features[2].AsSpan(0, 2), "0402");
    Check("tela: 255 quadros", Packets.Screen(Enumerable.Repeat((new byte[160 * 96 * 4], 50), 255).ToArray()).Length / 4096 == 1913);
    Check("tela: recusa 256", Throws(() => Packets.Screen(Enumerable.Repeat((new byte[160 * 96 * 4], 50), 256).ToArray())));
    Check("tela: percebe que parou", Throws(() => new Keyboard(new Fake { Ack = false }).UploadScreen(d)));
}
// Sem confirmação nada é gravado
{
    var f = new Fake { Status = 0 };
    Check("sem confirmação: erro", Throws(() => new Keyboard(f).SetLighting(new(Effect.Fixo, Rgb.Black, false, 5, 3, 0))));
    Check("sem confirmação: parou no início", f.Features.Count == 1);
}
// Confirmação perdida no meio aparece na contagem
{
    var k = new Keyboard(new Fake { StopAfter = 2 }); k.SetLighting(new(Effect.Fixo, Rgb.Black, false, 5, 3, 0));
    Check("confirmações perdidas são contadas", k.Unconfirmed == 2);
    k = new Keyboard(new Fake()); k.SetLighting(new(Effect.Fixo, Rgb.Black, false, 5, 3, 0));
    Check("tudo confirmado conta zero", k.Unconfirmed == 0);
}
Check("layout: 81 teclas", KeyLayout.Keys.Length == 81 && KeyLayout.ByIndex.Count == 81);

Console.WriteLine($"{passed} passaram, {failed} falharam");
return failed == 0 ? 0 : 1;

sealed class Fake : ITransport
{
    public readonly List<byte[]> Features = [], Screen = [];
    public readonly Queue<byte[]> Replies = new();
    public byte Status = 1; public bool Ack = true; public int StopAfter = int.MaxValue;
    bool _reading; 
    public void SetFeature(ReadOnlySpan<byte> p) { Features.Add(p.ToArray()); _reading = false; }
    public byte[] GetFeature()
    {
        if (_reading && Replies.Count > 0) return Replies.Dequeue();
        _reading = true;
        var r = new byte[64]; r[3] = StopAfter-- > 0 ? Status : (byte)0; return r;
    }
    public void WriteScreen(ReadOnlySpan<byte> b) => Screen.Add(b.ToArray());
    public bool WaitScreenAck(int ms) => Ack;
    public void Sleep(int ms) { }
    public void Dispose() { }
}
