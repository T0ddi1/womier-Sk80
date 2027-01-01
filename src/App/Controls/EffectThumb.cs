using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using SK80.Core;

namespace SK80.App.Controls;

/// <summary>Miniatura de um efeito numa matriz de LEDs. Só anima sob o mouse ou quando escolhida.</summary>
public sealed class EffectThumb : FrameworkElement
{
    const int Cols = 15, Rows = 5;
    static readonly Brush Back = Ui.Frozen("#191A1D"), Off = Ui.Frozen("#2A2C30");
    static event Action? LookChanged;
    static Rgb _color = new(255, 255, 255); static bool _random;
    static IReadOnlyDictionary<byte, Rgb>? _colors;
    // Qual tecla fica sob cada ponto, para a miniatura de "Por tecla".
    static readonly byte[,] KeyAt = Map();

    public static readonly DependencyProperty LightProperty = DependencyProperty.Register(nameof(Light), typeof(Core.Effect), typeof(EffectThumb), new FrameworkPropertyMetadata(Core.Effect.Fixo, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((EffectThumb)d)._t = Still((Core.Effect)e.NewValue)));
    public static readonly DependencyProperty ActiveProperty = DependencyProperty.Register(nameof(Active), typeof(bool), typeof(EffectThumb), new(false, (d, _) => ((EffectThumb)d).Toggle()));
    public Core.Effect Light { get => (Core.Effect)GetValue(LightProperty); set => SetValue(LightProperty, value); }
    public bool Active { get => (bool)GetValue(ActiveProperty); set => SetValue(ActiveProperty, value); }

    readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };
    double _t = 1.9;

    public EffectThumb()
    {
        _timer.Tick += (_, _) => { _t += 0.05; InvalidateVisual(); };
        Loaded += (_, _) => { LookChanged += InvalidateVisual; Toggle(); };
        Unloaded += (_, _) => { LookChanged -= InvalidateVisual; _timer.Stop(); };
    }

    /// <summary>Instante que melhor mostra o efeito parado. Os que reagem à digitação ficam apagados quase todo o tempo.</summary>
    static double Still(Core.Effect e)
    {
        int want = e switch { Core.Effect.Ondas or Core.Effect.Explosao or Core.Effect.Disparo or Core.Effect.AcendeAoTeclar or Core.Effect.Respirar => 1, Core.Effect.ApagaAoTeclar => -1, _ => 0 };
        if (want == 0) return 1.9;
        var look = new LightSim.Look(e, new(255, 255, 255), false, 5, 3);
        return Enumerable.Range(0, 80).Select(i => i * 0.13).MaxBy(t => want * Enumerable.Range(0, Cols * Rows).Sum(i => LightSim.At(look, (i % Cols + 0.5) / Cols, (i / Cols + 0.5) / Rows, (byte)i, t).G));
    }

    public static void SetLook(Rgb color, bool random, IReadOnlyDictionary<byte, Rgb> colors) { _color = color; _random = random; _colors = colors; LookChanged?.Invoke(); }

    void Toggle() { if (Active && IsLoaded && SystemParameters.ClientAreaAnimation) _timer.Start(); else _timer.Stop(); }

    static byte[,] Map()
    {
        var m = new byte[Cols, Rows];
        for (int c = 0; c < Cols; c++)
            for (int r = 0; r < Rows; r++)
            {
                double x = 72 + (c + 0.5) / Cols * 656, y = 93 + r * 40.5;
                m[c, r] = KeyLayout.Keys.MinBy(k => Math.Abs(Math.Clamp(x, k.X, k.X + k.W) - x) + Math.Abs(k.Y + 14 - y) * 2)!.Index;
            }
        return m;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(Back, null, new(0, 0, ActualWidth, ActualHeight), 5, 5);
        double cw = (ActualWidth - 12) / Cols, ch = (ActualHeight - 12) / Rows;
        var look = new LightSim.Look(Light, _color, _random, 5, 3, _colors);
        for (int c = 0; c < Cols; c++)
            for (int r = 0; r < Rows; r++)
            {
                var l = LightSim.At(look, (c + 0.5) / Cols, (r + 0.5) / Rows, Light == Core.Effect.PorTecla ? KeyAt[c, r] : (byte)(r * Cols + c), _t);
                var b = l.R + l.G + l.B < 90 ? Off : Ui.Frozen(l);
                dc.DrawRoundedRectangle(b, null, new(6 + c * cw + 0.75, 6 + r * ch + 0.75, cw - 1.5, ch - 1.5), 1.2, 1.2);
            }
    }
}
