using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SK80.Core;

namespace SK80.App.Controls;

/// <summary>
/// Desenho do SK80. A luz aparece entre as teclas, como no teclado de verdade.
/// Clique seleciona, arrastar seleciona uma área, Ctrl soma à seleção, as setas andam de tecla em tecla.
/// </summary>
public sealed class KeyboardView : FrameworkElement
{
    static readonly Rect Body = new(58, 14, 684, 282), Bezel = new(652, 23, 78, 42), Glass = new(661, 26, 60, 36);
    static readonly Brush CaseFill = Fade("#1C1D20", "#101113"), CaseLine = Ui.Frozen("#43464D"), Hole = Ui.Frozen("#08090A"), GlassOff = Ui.Frozen("#050506"),
        Face = Fade("#33353A", "#232529"), FaceHot = Fade("#43464D", "#2F3237"), Bone = Fade("#F2EEE4", "#DAD4C5"), Ink = Ui.Frozen("#EDEAE2"), DarkInk = Ui.Frozen("#1B1C1F"), Mark = Ui.Frozen("#EAE5D9"), Lasso = Ui.Frozen("#26EAE5D9");
    static readonly Typeface Type = new("Bahnschrift");

    public HashSet<byte> Selected { get; } = [];
    /// <summary>Cor da luz sob cada tecla. Sem isto, o teclado aparece apagado.</summary>
    public Func<KeyDef, Color>? Light { get; set; }
    /// <summary>Nova função da tecla; quando há, a tecla é desenhada clara, como uma tecla trocada.</summary>
    public Func<KeyDef, string>? Caption { get; set; }
    public bool MultiSelect { get; set; } = true;
    public bool Interactive { get => IsHitTestVisible; set { IsHitTestVisible = value; Focusable = value; } }
    public event Action? SelectionChanged;

    /// <summary>Parte do desenho que aparece. A página da telinha usa só o canto da tela.</summary>
    public static readonly DependencyProperty ViewProperty = DependencyProperty.Register(nameof(View), typeof(Rect), typeof(KeyboardView), new FrameworkPropertyMetadata(Body, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
    public Rect View { get => (Rect)GetValue(ViewProperty); set => SetValue(ViewProperty, value); }

    /// <summary>O que está na telinha. Uma só imagem para todos os desenhos do teclado.</summary>
    public static ImageSource? Screen { get; set; }

    Point? _down;
    Rect _lasso = Rect.Empty;
    KeyDef? _hover;

    public KeyboardView()
    {
        Focusable = true; Cursor = Cursors.Hand; ClipToBounds = true;
        FocusVisualStyle = null;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        L.Bind(this, System.Windows.Automation.AutomationProperties.NameProperty, "Desenho do teclado");
    }

    static Brush Fade(string a, string b) { var g = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), 90); g.Freeze(); return g; }
    double S => ActualWidth / View.Width;
    Rect At(Rect r) => new((r.X - View.X) * S, (r.Y - View.Y) * S, r.Width * S, r.Height * S);
    static Rect Foot(KeyDef k) => new(k.X - 6.1, k.Y - 6.2, k.W + 12.2, k.H + 12.4);
    KeyDef? Hit(Point p) => KeyLayout.Keys.FirstOrDefault(k => At(Foot(k)).Contains(p));

    protected override Size MeasureOverride(Size a)
    {
        double w = double.IsInfinity(a.Width) ? View.Width : a.Width;
        if (!double.IsInfinity(a.Height)) w = Math.Min(w, a.Height * View.Width / View.Height);
        return new(w, w * View.Height / View.Width);
    }
    protected override Size ArrangeOverride(Size f) => MeasureOverride(f);

    protected override void OnRender(DrawingContext dc)
    {
        double s = S, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var body = At(Body); body.Inflate(-0.5, -0.5);
        dc.DrawRoundedRectangle(CaseFill, new Pen(CaseLine, 1), body, 13 * s, 13 * s);
        var bezel = At(Bezel);
        dc.DrawRoundedRectangle(Hole, new Pen(CaseLine, 0.8), bezel, 4 * s, 4 * s);
        dc.DrawRectangle(GlassOff, null, At(Glass));
        if (Screen is { } img) dc.DrawImage(img, At(Glass));

        foreach (var k in KeyLayout.Keys)
        {
            var foot = At(Foot(k));
            if (foot.Right < 0 || foot.X > ActualWidth || foot.Y > ActualHeight) continue;
            var c = Light?.Invoke(k) ?? Colors.Black;
            bool lit = c.R + c.G + c.B > 24;
            dc.DrawRoundedRectangle(lit ? Ui.Frozen(c) : Hole, null, foot, 3.5 * s, 3.5 * s);
            // Saia da tecla, tingida pela luz de baixo
            var skirt = foot; skirt.Inflate(-2.1 * s, -2.1 * s);
            dc.DrawRoundedRectangle(Ui.Frozen(Color.FromRgb((byte)(12 + c.R * 0.24), (byte)(13 + c.G * 0.24), (byte)(14 + c.B * 0.24))), null, skirt, 4 * s, 4 * s);
            var caption = Caption?.Invoke(k) ?? "";
            bool swapped = caption.Length > 0, on = Selected.Contains(k.Index);
            var top = new Rect(skirt.X + 2.6 * s, skirt.Y + 1.4 * s, skirt.Width - 5.2 * s, skirt.Height - 5.6 * s);
            dc.DrawRoundedRectangle(swapped ? Bone : k == _hover || on ? FaceHot : Face, null, top, 3.4 * s, 3.4 * s);
            if (on) { var ring = foot; ring.Inflate(-0.6 * s, -0.6 * s); dc.DrawRoundedRectangle(null, new Pen(Mark, Math.Max(2, 1.7 * s)), ring, 4.5 * s, 4.5 * s); }
            var ink = swapped ? DarkInk : Ink;
            if (!swapped) Put(dc, L.Cap(k.Label), (k.Label.Length == 1 ? 11.5 : 8.6) * s, ink, top, 0.5, dpi);
            else { Put(dc, L.Cap(k.Label), 6.4 * s, ink, top, 0.1, dpi, 0.62); Put(dc, caption, 8 * s, ink, top, 0.82, dpi); }
        }
        if (!_lasso.IsEmpty) dc.DrawRoundedRectangle(Lasso, new Pen(Mark, 1), _lasso, 3, 3);
    }

    static void Put(DrawingContext dc, string text, double size, Brush b, Rect r, double place, double dpi, double opacity = 1)
    {
        if (size < 3 || r.Width < 4) return;
        var t = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Type, size, b, dpi) { MaxTextWidth = r.Width, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
        if (opacity < 1) dc.PushOpacity(opacity);
        dc.DrawText(t, new(r.X, r.Y + (r.Height - t.Height) * place));
        if (opacity < 1) dc.Pop();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); _down = e.GetPosition(this); CaptureMouse(); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_down is not { } d) { var h = Hit(p); if (h != _hover) { _hover = h; InvalidateVisual(); } return; }
        if (!MultiSelect) return;
        var r = new Rect(d, p);
        if (r.Width + r.Height < 8 && _lasso.IsEmpty) return;
        _lasso = r;
        InvalidateVisual();
    }
    protected override void OnMouseLeave(MouseEventArgs e) { _hover = null; InvalidateVisual(); }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_down is not { } d) return;
        bool add = MultiSelect && (System.Windows.Input.Keyboard.Modifiers & ModifierKeys.Control) != 0, click = _lasso.IsEmpty;
        var hits = click ? (Hit(d) is { } one ? [one] : []) : KeyLayout.Keys.Where(k => At(Foot(k)).IntersectsWith(_lasso)).ToArray();
        _down = null; _lasso = Rect.Empty;
        ReleaseMouseCapture();
        if (!add) Selected.Clear();
        foreach (var k in hits) if (!(click && add && Selected.Remove(k.Index))) Selected.Add(k.Index);
        InvalidateVisual();
        SelectionChanged?.Invoke();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        (int x, int y)? d = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => null };
        if (d is not { } dir) return;
        e.Handled = true;
        var from = Selected.Count > 0 ? KeyLayout.ByIndex[Selected.Last()] : KeyLayout.Keys[0];
        double Cx(KeyDef k) => k.X + k.W / 2.0;
        var next = KeyLayout.Keys.Where(k => dir.x != 0 ? Math.Abs(k.Y - from.Y) < 15 && (Cx(k) - Cx(from)) * dir.x > 1 : (k.Y - from.Y) * dir.y > 15)
            .MinBy(k => dir.x != 0 ? Math.Abs(Cx(k) - Cx(from)) : Math.Abs(k.Y - from.Y) * 4 + Math.Max(0, Math.Abs(Cx(k) - Cx(from)) - k.W / 2.0));
        if (next is null) return;
        Selected.Clear(); Selected.Add(next.Index);
        InvalidateVisual();
        SelectionChanged?.Invoke();
    }
}
