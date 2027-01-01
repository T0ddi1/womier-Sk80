using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SK80.App.Controls;

/// <summary>
/// Mostra a imagem com uma moldura do que vai para a telinha. Em "Inteira" a moldura pode ser maior que a imagem.
/// Arrastar move, os cantos e a roda do mouse mudam o tamanho, e o teclado também funciona.
/// </summary>
public sealed class CropEditor : FrameworkElement
{
    static readonly Brush Shade = Solid(Color.FromArgb(185, 0x19, 0x1A, 0x1D)), Bone = Solid(Color.FromRgb(0xEA, 0xE5, 0xD9)), Dark = Solid(Color.FromArgb(120, 0, 0, 0)), Third = Solid(Color.FromArgb(90, 255, 255, 255));
    BitmapSource? _image;
    Framing? _framing;
    Point _grab; Rect _start; int _corner = -1; // -1 nada, 0 a 3 cantos, 4 mover

    public event Action<Framing>? Changed;

    public CropEditor()
    {
        Focusable = true;
        ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    static Brush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    public void Show(BitmapSource? image, Framing framing) { _image = image; _framing = framing; InvalidateVisual(); }

    /// <summary>A moldura mais aberta possível, em pixels da imagem. Define a escala, para nada pular durante o arraste.</summary>
    Rect Widest => (_framing! with { Zoom = 1 }).Crop(_image!.PixelWidth, _image.PixelHeight);
    double Scale
    {
        get
        {
            if (_image is null || _framing is null) return 1;
            var w = Widest;
            return Math.Max(0.01, Math.Min((ActualWidth - 20) / Math.Max(w.Width, _image.PixelWidth), (ActualHeight - 20) / Math.Max(w.Height, _image.PixelHeight)));
        }
    }
    Rect ImageRect
    {
        get
        {
            double w = _image!.PixelWidth * Scale, h = _image.PixelHeight * Scale;
            return new((ActualWidth - w) / 2, (ActualHeight - h) / 2, w, h);
        }
    }
    internal Rect CropRect
    {
        get
        {
            var c = _framing!.Crop(_image!.PixelWidth, _image.PixelHeight);
            var i = ImageRect;
            return new(i.X + c.X * Scale, i.Y + c.Y * Scale, c.Width * Scale, c.Height * Scale);
        }
    }
    bool Cropping => _image is not null && _framing is not null;

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new(0, 0, ActualWidth, ActualHeight)); // recebe o mouse
        if (_image is null || ActualWidth < 32 || ActualHeight < 32) return;
        var i = ImageRect;
        var c = CropRect;
        if (_framing!.Mode == FitMode.Inteira) dc.DrawRectangle(new SolidColorBrush(_framing.Background), null, c);
        dc.DrawImage(_image, i);
        dc.DrawGeometry(Shade, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(i), new RectangleGeometry(c)));
        if (IsMouseCaptured)
        {
            var thin = new Pen(Third, 1);
            for (int n = 1; n < 3; n++)
            {
                dc.DrawLine(thin, new(c.X + c.Width * n / 3, c.Y), new(c.X + c.Width * n / 3, c.Bottom));
                dc.DrawLine(thin, new(c.X, c.Y + c.Height * n / 3), new(c.Right, c.Y + c.Height * n / 3));
            }
        }
        dc.DrawRectangle(null, new Pen(Dark, 3), c);
        dc.DrawRectangle(null, new Pen(Bone, IsKeyboardFocused ? 2 : 1), c);
        // Cantos em L, como no visor de uma câmera.
        double arm = Math.Min(22, c.Width / 4);
        foreach (var (p, dx, dy) in new[] { (c.TopLeft, 1, 1), (c.TopRight, -1, 1), (c.BottomRight, -1, -1), (c.BottomLeft, 1, -1) })
        {
            var g = new StreamGeometry();
            using (var x = g.Open()) { x.BeginFigure(new(p.X + arm * dx, p.Y), false, false); x.LineTo(p, true, false); x.LineTo(new(p.X, p.Y + arm * dy), true, false); }
            dc.DrawGeometry(null, new Pen(Dark, 7), g);
            dc.DrawGeometry(null, new Pen(Bone, 4), g);
        }
    }

    static Point[] Corners(Rect c) => [c.TopLeft, c.TopRight, c.BottomRight, c.BottomLeft];

    int Hit(Point p)
    {
        if (!Cropping) return -1;
        var c = CropRect;
        int n = Array.FindIndex(Corners(c), q => (q - p).Length < 16);
        return n >= 0 ? n : c.Contains(p) ? 4 : -1;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        if (!Grab(e.GetPosition(this))) return;
        CaptureMouse();
        InvalidateVisual();
    }

    internal bool Grab(Point p)
    {
        _corner = Hit(_grab = p);
        if (_corner >= 0) _start = CropRect;
        return _corner >= 0;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (!IsMouseCaptured)
        {
            Cursor = Hit(p) switch { 0 or 2 => Cursors.SizeNWSE, 1 or 3 => Cursors.SizeNESW, 4 => Cursors.SizeAll, _ => null };
            return;
        }
        DragTo(p);
    }

    internal void DragTo(Point p)
    {
        var i = ImageRect;
        if (_corner == 4)
        {
            Apply(_framing!.Zoom, _start.X + _start.Width / 2 + p.X - _grab.X, _start.Y + _start.Height / 2 + p.Y - _grab.Y);
            return;
        }
        if (_framing!.Mode == FitMode.Inteira)
        {
            // A moldura pode estar presa no centro, então cresce e encolhe a partir dele.
            double cx = _start.X + _start.Width / 2, cy = _start.Y + _start.Height / 2, half = Math.Max(Math.Abs(p.X - cx), Math.Abs(p.Y - cy) * _start.Width / _start.Height);
            Apply(Widest.Width * Scale / Math.Max(1, half * 2), cx, cy);
            return;
        }
        // O canto oposto fica parado enquanto este é arrastado.
        var anchor = Corners(_start)[(_corner + 2) % 4];
        bool left = _corner is 0 or 3, top = _corner is 0 or 1;
        double ratio = _start.Width / _start.Height;
        double w = Math.Max(Math.Abs(p.X - anchor.X), Math.Abs(p.Y - anchor.Y) * ratio);
        double roomX = left ? anchor.X - i.X : i.Right - anchor.X, roomY = top ? anchor.Y - i.Y : i.Bottom - anchor.Y;
        double full = Widest.Width * Scale;
        w = Math.Clamp(Math.Min(w, Math.Min(roomX, roomY * ratio)), full / Framing.MaxZoom, full);
        Apply(full / w, anchor.X + (left ? -w : w) / 2, anchor.Y + (top ? -w : w) / ratio / 2);
    }

    void Apply(double zoom, double centerX, double centerY)
    {
        var i = ImageRect;
        _framing = _framing! with { Zoom = Math.Clamp(zoom, 1, Framing.MaxZoom), CenterX = (centerX - i.X) / i.Width, CenterY = (centerY - i.Y) / i.Height };
        // Guarda o centro já limitado às bordas, para o próximo arraste partir do lugar visível.
        var c = CropRect;
        _framing = _framing with { CenterX = (c.X + c.Width / 2 - i.X) / i.Width, CenterY = (c.Y + c.Height / 2 - i.Y) / i.Height };
        InvalidateVisual();
        Changed?.Invoke(_framing);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); InvalidateVisual(); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { if (Cropping) { Nudge(e.Delta > 0 ? 1.1 : 1 / 1.1, 0, 0); e.Handled = true; } }
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
    protected override void OnRenderSizeChanged(SizeChangedInfo i) => InvalidateVisual();

    void Nudge(double zoom, double dx, double dy)
    {
        var c = CropRect;
        Apply(_framing!.Zoom * zoom, c.X + c.Width / 2 + dx, c.Y + c.Height / 2 + dy);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!Cropping) return;
        double d = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 20 : 4;
        switch (e.Key)
        {
            case Key.Left: Nudge(1, -d, 0); break;
            case Key.Right: Nudge(1, d, 0); break;
            case Key.Up: Nudge(1, 0, -d); break;
            case Key.Down: Nudge(1, 0, d); break;
            case Key.Add or Key.OemPlus: Nudge(1.1, 0, 0); break;
            case Key.Subtract or Key.OemMinus: Nudge(1 / 1.1, 0, 0); break;
            default: return;
        }
        e.Handled = true;
    }
}
