using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace SK80.App.Controls;

/// <summary>Tira de quadros do GIF. As alças escolhem o trecho, clicar no meio vai até o quadro. I e O marcam início e fim.</summary>
public sealed class Timeline : FrameworkElement
{
    const double Grip = 11;
    static readonly Brush Back = Ui.Frozen("#191A1D"), Shade = Ui.Frozen("#C8191A1D"), Bone = Ui.Frozen("#EAE5D9"), Dark = Ui.Frozen("#6B6657"), Line = Ui.Frozen("#FFFFFF");
    IReadOnlyList<SourceFrame> _frames = [];
    int _first, _last, _at, _drag; // arraste: 1 início, 2 fim, 3 posição

    public event Action<int, int>? TrimChanged;
    public event Action<int>? Scrubbed;

    public Timeline()
    {
        Height = 58; Focusable = true; ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.LowQuality);
        L.Bind(this, System.Windows.Automation.AutomationProperties.NameProperty, "Linha do tempo do GIF");
    }

    public void Show(IReadOnlyList<SourceFrame> frames, int first, int last, int at) { _frames = frames; _first = first; _last = last; _at = at; InvalidateVisual(); }

    double Inner => Math.Max(1, ActualWidth - Grip * 2);
    double X(int frame) => Grip + Inner * frame / Math.Max(1, _frames.Count);
    int FrameAt(double x) => (int)Math.Clamp((x - Grip) / Inner * _frames.Count, 0, _frames.Count - 1);

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(Back, null, new(0, 0, ActualWidth, ActualHeight), 7, 7);
        if (_frames.Count == 0 || ActualWidth < 60) return;
        double h = ActualHeight - 8, w = Math.Clamp(h * _frames[0].Image.PixelWidth / _frames[0].Image.PixelHeight, 24, 140);
        dc.PushClip(new RectangleGeometry(new(Grip, 4, Inner, h)));
        for (double x = Grip; x < Grip + Inner; x += w) dc.DrawImage(_frames[FrameAt(x + w / 2)].Image, new(x, 4, w - 1, h));
        dc.Pop();
        double a = X(_first), b = X(_last + 1);
        dc.DrawRectangle(Shade, null, new(Grip, 4, Math.Max(0, a - Grip), h));
        dc.DrawRectangle(Shade, null, new(b, 4, Math.Max(0, Grip + Inner - b), h));
        // Moldura do trecho
        dc.DrawRectangle(Bone, null, new(a, 0, b - a, 3)); dc.DrawRectangle(Bone, null, new(a, ActualHeight - 3, b - a, 3));
        dc.DrawRoundedRectangle(Bone, null, new(a - Grip, 0, Grip, ActualHeight), 4, 4); dc.DrawRoundedRectangle(Bone, null, new(b, 0, Grip, ActualHeight), 4, 4);
        foreach (var x in new[] { a - Grip / 2, b + Grip / 2 }) dc.DrawRoundedRectangle(Dark, null, new(x - 1, ActualHeight / 2 - 8, 2, 16), 1, 1);
        double p = X(_at) + Inner / _frames.Count / 2;
        dc.DrawRectangle(Back, null, new(p - 2, 3, 4, ActualHeight - 6)); dc.DrawRectangle(Line, null, new(p - 1, 3, 2, ActualHeight - 6));
        if (IsKeyboardFocused) dc.DrawRoundedRectangle(null, new Pen(Bone, 1.5), new(0.75, 0.75, ActualWidth - 1.5, ActualHeight - 1.5), 7, 7);
    }

    int Part(double x) => Math.Abs(x - (X(_first) - Grip / 2)) < Grip ? 1 : Math.Abs(x - (X(_last + 1) + Grip / 2)) < Grip ? 2 : 3;
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); Press(e.GetPosition(this).X); CaptureMouse(); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        double x = e.GetPosition(this).X;
        if (IsMouseCaptured) Pull(x); else Cursor = Part(x) == 3 ? Cursors.Hand : Cursors.SizeWE;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    internal void Press(double x) { _drag = Part(x); if (_drag == 3) Pull(x); }
    internal void Pull(double x)
    {
        int n = _frames.Count;
        if (n == 0) return;
        if (_drag == 1) Trim((int)Math.Clamp(Math.Round((x + Grip / 2 - Grip) / Inner * n), 0, _last), _last);
        else if (_drag == 2) Trim(_first, (int)Math.Clamp(Math.Round((x - Grip / 2 - Grip) / Inner * n) - 1, _first, n - 1));
        else Scrubbed?.Invoke(Math.Clamp(FrameAt(x), _first, _last));
    }

    void Trim(int first, int last) { if (first != _first || last != _last) TrimChanged?.Invoke(first, last); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_frames.Count == 0) return;
        switch (e.Key)
        {
            case Key.Left: Scrubbed?.Invoke(Math.Max(_first, _at - 1)); break;
            case Key.Right: Scrubbed?.Invoke(Math.Min(_last, _at + 1)); break;
            case Key.I: Trim(_at, _last); break;
            case Key.O: Trim(_first, _at); break;
            case Key.Home: Trim(0, _last); break;
            case Key.End: Trim(_first, _frames.Count - 1); break;
            default: return;
        }
        e.Handled = true;
    }
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
}
