using System.Windows.Media;
using SK80.Core;

namespace SK80.App.Controls;

/// <summary>
/// Imita os efeitos do teclado para a pessoa escolher sem testar um por um.
/// É uma aproximação pelo nome de cada efeito: o desenho exato vive no firmware.
/// </summary>
static class LightSim
{
    /// <param name="Colors">Cores por tecla, usadas só em "Por tecla".</param>
    public sealed record Look(Core.Effect Effect, Rgb Color, bool Random, double Brightness, double Speed, IReadOnlyDictionary<byte, Rgb>? Colors = null);

    static double Hash(double n) { double v = Math.Sin(n * 127.1 + 311.7) * 43758.5453; return v - Math.Floor(v); }
    static double Frac(double v) => v - Math.Floor(v);
    static double Bump(double d, double width) => Math.Max(0, 1 - Math.Abs(d) / width);

    /// <summary>x e y de 0 a 1 no teclado; t em segundos.</summary>
    public static Color At(Look l, double x, double y, byte key, double t)
    {
        if (l.Effect == Core.Effect.Desligado) return Color.FromRgb(0, 0, 0);
        if (l.Effect == Core.Effect.PorTecla) return Lit(l.Colors is not null && l.Colors.TryGetValue(key, out var own) ? own : Rgb.Black, l.Brightness / 5);
        t *= 0.35 + l.Speed * 0.28;
        double level = 1, hue = x, dx = (x - 0.5) * 2.4, dy = y - 0.5;
        bool rainbow = l.Random;
        // Uma tecla apertada por vez, em lugares sorteados, para os efeitos que reagem à digitação.
        double beat = Math.Floor(t / 0.8), age = Frac(t / 0.8), px = Hash(beat), py = Hash(beat + 0.5), pd = Math.Sqrt(Math.Pow((x - px) * 2.4, 2) + Math.Pow(y - py, 2));
        switch (l.Effect)
        {
            case Core.Effect.Fixo: break;
            case Core.Effect.Respirar: level = 0.5 - 0.5 * Math.Cos(t * 2.2); hue = Hash(Math.Floor(t * 2.2 / Math.Tau)); break;
            case Core.Effect.Espectro: rainbow = true; hue = t * 0.15; break;
            case Core.Effect.Colorido: rainbow = true; hue = Hash(key) + t * 0.12; break;
            case Core.Effect.Ondas: level = Bump(pd - age * 1.6, 0.35) * (1 - age * 0.5); hue = px; break;
            case Core.Effect.Explosao: level = Math.Max(0, 1 - age) * Bump(Math.Max(0, pd - age * 1.1), 0.5); hue = px + pd * 0.4; break;
            case Core.Effect.Disparo: level = Math.Abs(y - py) < 0.13 ? Bump(Math.Abs(x - px) - age * 1.1, 0.16) : 0; hue = py; break;
            case Core.Effect.AcendeAoTeclar: level = pd < 0.16 ? 1 - age : 0; hue = px; break;
            case Core.Effect.ApagaAoTeclar: level = pd < 0.16 ? age : 1; break;
            case Core.Effect.Rolagem: rainbow = true; hue = y * 0.6 - t * 0.25; break;
            case Core.Effect.Ondulante: level = l.Random ? 1 : 0.15 + 0.85 * Math.Pow(0.5 + 0.5 * Math.Sin((x - t * 0.3) * Math.Tau), 2); hue = x - t * 0.3; break;
            case Core.Effect.Fluxo: double at = Frac(t * 0.16) * 6, row = Math.Floor(at); double head = row % 2 == 0 ? at - row : 1 - at + row; level = Math.Abs(y * 5 - row) < 0.6 ? Bump(x - head, 0.28) : 0; hue = head; break;
            case Core.Effect.Rotacao: hue = Math.Atan2(dy, dx) / Math.Tau + t * 0.2; level = l.Random ? 1 : Math.Pow(0.5 + 0.5 * Math.Cos(hue * Math.Tau), 2); break;
            case Core.Effect.DoCentro: hue = Math.Sqrt(dx * dx + dy * dy) * 0.7 - t * 0.35; level = l.Random ? 1 : Math.Pow(0.5 + 0.5 * Math.Cos(hue * Math.Tau), 2); break;
            case Core.Effect.Pulsar: level = Bump(Math.Max(0, Math.Sqrt(dx * dx + dy * dy) - (0.5 - 0.5 * Math.Cos(t * 2)) * 1.3), 0.3); hue = t * 0.1; break;
            case Core.Effect.Inclinado: hue = x + y * 0.35 - t * 0.3; level = l.Random ? 1 : Math.Pow(0.5 + 0.5 * Math.Cos(hue * Math.Tau * 1.5), 2); break;
            case Core.Effect.VaiEVem: double p = Math.Abs(Frac(t * 0.25) * 2 - 1); level = Bump(x - p, 0.2); hue = p; break;
            case Core.Effect.Chuva: double col = Math.Floor(x * 15), fall = Frac(t * (0.35 + Hash(col) * 0.4) + Hash(col + 9)) * 1.6 - 0.2; level = y <= fall + 0.05 ? Bump(fall - y, 0.5) : 0; hue = Hash(col); break;
            case Core.Effect.Cintilante: level = Math.Pow(Math.Max(0, Math.Sin(t * (1 + Hash(key + 3)) + Hash(key) * 9)), 3); hue = Hash(key + 7); break;
        }
        return Lit(rainbow ? ColorPicker.FromHsv(Frac(hue) * 360, 1, 1) : l.Color, level * l.Brightness / 5);
    }

    static Color Lit(Rgb c, double k) { k = Math.Clamp(k, 0, 1); return Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k)); }
}
