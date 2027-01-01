using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SK80.Core;

namespace SK80.App.Controls;

/// <summary>Seletor de cor: quadro de saturação e brilho, faixa de matiz, código e cores prontas.</summary>
public sealed class ColorPicker : StackPanel
{
    static readonly string[] Swatches = ["#FFFFFF", "#FF0000", "#FF6A00", "#FFD500", "#00E04B", "#00D5FF", "#0055FF", "#8A2BFF", "#FF2BB5", "#000000"];
    readonly SquareArea _square = new() { Height = 150 };
    readonly HueBar _hue = new() { Margin = new(0, 10, 0, 12) };
    readonly TextBox _hex = new() { Width = 92, MaxLength = 7 };
    readonly Border _preview = new() { Width = 36, Height = 36, CornerRadius = new(7), Margin = new(0, 0, 8, 0) };
    double _h, _s = 1, _v = 1;
    bool _updating;

    public event Action? ColorChanged;

    public ColorPicker()
    {
        L.Bind(_hue, System.Windows.Automation.AutomationProperties.NameProperty, "Matiz");
        L.Bind(_hex, System.Windows.Automation.AutomationProperties.NameProperty, "Código da cor");
        Children.Add(_square);
        Children.Add(_hue);
        var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 5, Margin = new(14, 0, 0, 0) };
        foreach (var s in Swatches)
        {
            var b = new Button { Height = 18, Margin = new(3, 0, 3, 0), ToolTip = s, Template = SwatchTemplate(s) };
            System.Windows.Automation.AutomationProperties.SetName(b, s);
            b.Click += (_, _) => { if (TryParse(s, out var c)) { Value = c; ColorChanged?.Invoke(); } };
            row.Children.Add(b);
        }
        var line = new DockPanel();
        line.Children.Add(_preview); line.Children.Add(_hex); line.Children.Add(row);
        Children.Add(line);

        _square.Picked += (s, v) => { _s = s; _v = v; Refresh(); ColorChanged?.Invoke(); };
        _hue.ValueChanged += (_, _) => { if (_updating) return; _h = _hue.Value; if (_s == 0) _s = 1; if (_v == 0) _v = 1; Refresh(); ColorChanged?.Invoke(); };
        _hex.TextChanged += (_, _) =>
        {
            if (_updating || !TryParse(_hex.Text, out var c)) return;
            ToHsv(c); Refresh(keepText: true); ColorChanged?.Invoke();
        };
        Refresh();
    }

    public Rgb Value
    {
        get => FromHsv(_h, _s, _v);
        set { ToHsv(value); Refresh(); }
    }

    void Refresh(bool keepText = false)
    {
        _updating = true;
        _square.Set(ToColor(FromHsv(_h, 1, 1)), _s, _v);
        _hue.Value = _h;
        _preview.Background = new SolidColorBrush(ToColor(Value));
        if (!keepText) _hex.Text = Value.Hex;
        _updating = false;
    }

    static ControlTemplate SwatchTemplate(string hex)
    {
        var f = new FrameworkElementFactory(typeof(Border));
        f.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        f.SetValue(Border.BackgroundProperty, Ui.Frozen(hex));
        f.SetValue(Border.BorderBrushProperty, Ui.Frozen("#5A5E67"));
        f.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        f.Name = "b";
        var t = new ControlTemplate(typeof(Button)) { VisualTree = f };
        var over = new Trigger { Property = IsMouseOverProperty, Value = true };
        over.Setters.Add(new Setter(Border.BorderBrushProperty, Ui.Frozen("#EAE5D9"), "b"));
        t.Triggers.Add(over);
        return t;
    }

    public static Color ToColor(Rgb c) => Color.FromRgb(c.R, c.G, c.B);

    public static bool TryParse(string text, out Rgb c)
    {
        text = text.Trim().TrimStart('#');
        c = default;
        if (text.Length != 6 || !int.TryParse(text, System.Globalization.NumberStyles.HexNumber, null, out int v)) return false;
        c = new((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public static Rgb FromHsv(double h, double s, double v)
    {
        double F(double n) { double k = (n + h / 60) % 6; return v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)); }
        return new((byte)Math.Round(F(5) * 255), (byte)Math.Round(F(3) * 255), (byte)Math.Round(F(1) * 255));
    }

    void ToHsv(Rgb c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), d = max - Math.Min(r, Math.Min(g, b));
        _v = max; _s = max == 0 ? 0 : d / max;
        if (d == 0) return; // cinza não tem matiz; mantém o atual
        double h = max == r ? (g - b) / d : max == g ? 2 + (b - r) / d : 4 + (r - g) / d;
        _h = (h * 60 + 360) % 360;
    }

    /// <summary>Faixa de matiz. É um Slider só no comportamento; o desenho é próprio.</summary>
    sealed class HueBar : Slider
    {
        static readonly Brush Rainbow = Make();
        public HueBar()
        {
            Maximum = 359; SmallChange = 2; LargeChange = 20; Height = 20; Cursor = Cursors.Hand; Template = new ControlTemplate(typeof(HueBar));
            ValueChanged += (_, _) => InvalidateVisual();
        }
        static Brush Make()
        {
            var g = new LinearGradientBrush { EndPoint = new(1, 0) };
            for (int i = 0; i <= 6; i++) g.GradientStops.Add(new(ToColor(FromHsv(i * 60 % 360, 1, 1)), i / 6.0));
            g.Freeze(); return g;
        }
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRoundedRectangle(Rainbow, null, new(0, 4, ActualWidth, 12), 4, 4);
            double x = 4 + Value / Maximum * (ActualWidth - 8);
            dc.DrawRoundedRectangle(Ui.Frozen(ToColor(FromHsv(Value, 1, 1))), new Pen(Brushes.Black, 4), new(x - 4, 1.5, 8, 17), 3, 3);
            dc.DrawRoundedRectangle(null, new Pen(Brushes.White, 2), new(x - 4, 1.5, 8, 17), 3, 3);
        }
        void Pick(MouseEventArgs e) => Value = Math.Clamp((e.GetPosition(this).X - 4) / (ActualWidth - 8), 0, 1) * Maximum;
        protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); CaptureMouse(); Pick(e); e.Handled = true; }
        protected override void OnPreviewMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Pick(e); }
        protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); e.Handled = true; }
    }

    sealed class SquareArea : FrameworkElement
    {
        Color _hue; double _s, _v;
        public event Action<double, double>? Picked;
        public SquareArea() => Cursor = Cursors.Cross;
        public void Set(Color hue, double s, double v) { _hue = hue; _s = s; _v = v; InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            var r = new Rect(0, 0, ActualWidth, ActualHeight);
            dc.DrawRoundedRectangle(new LinearGradientBrush(System.Windows.Media.Colors.White, _hue, 0), null, r, 7, 7);
            dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), System.Windows.Media.Colors.Black, 90), null, r, 7, 7);
            var p = new Point(_s * ActualWidth, (1 - _v) * ActualHeight);
            dc.DrawEllipse(null, new Pen(Brushes.Black, 3.5), p, 7, 7);
            dc.DrawEllipse(null, new Pen(Brushes.White, 2), p, 7, 7);
        }

        void Pick(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            Picked?.Invoke(Math.Clamp(p.X / ActualWidth, 0, 1), 1 - Math.Clamp(p.Y / ActualHeight, 0, 1));
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { CaptureMouse(); Pick(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Pick(e); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();
    }
}

/// <summary>Amostra de cor que abre o seletor ao lado.</summary>
public sealed class ColorWell : Button
{
    readonly Border _chip = new() { Width = 22, Height = 16, CornerRadius = new(4), BorderThickness = new(1), BorderBrush = Ui.Frozen("#66FFFFFF"), Margin = new(0, 0, 9, 0) };
    readonly TextBlock _text = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly ColorPicker _picker = new() { Width = 268 };
    readonly System.Windows.Controls.Primitives.Popup _popup;
    public event Action? ColorChanged;

    public ColorWell()
    {
        SetResourceReference(StyleProperty, typeof(Button));
        HorizontalContentAlignment = HorizontalAlignment.Left;
        Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { _chip, _text } };
        var box = new Border { Child = _picker, Padding = new(14), Margin = new(12), CornerRadius = new(10), BorderThickness = new(1), Background = Ui.Frozen("#383B41"), BorderBrush = Ui.Frozen("#4B4F57"), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 4, Direction = 270, Opacity = 0.45 } };
        _popup = new() { Child = box, PlacementTarget = this, StaysOpen = false, AllowsTransparency = true, PopupAnimation = System.Windows.Controls.Primitives.PopupAnimation.Fade };
        box.KeyDown += (_, e) => { if (e.Key == Key.Escape) { _popup.IsOpen = false; Focus(); } };
        _picker.ColorChanged += () => { Show(); ColorChanged?.Invoke(); };
        Click += (_, _) => _popup.IsOpen = true;
        Show();
    }

    public Color Color { get => ColorPicker.ToColor(_picker.Value); set { _picker.Value = new(value.R, value.G, value.B); Show(); } }
    void Show() { _chip.Background = new SolidColorBrush(Color); _text.Text = _picker.Value.Hex; }
}
