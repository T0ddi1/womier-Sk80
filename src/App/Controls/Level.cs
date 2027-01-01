using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SK80.App.Controls;

/// <summary>Valor de poucos passos, como o brilho de 0 a 5: um bloco por passo. Herda de Slider para o teclado e os leitores de tela funcionarem.</summary>
public sealed class Level : Slider
{
    static readonly Brush On = Ui.Frozen("#EAE5D9"), Off = Ui.Frozen("#191A1D"), Hot = Ui.Frozen("#34363B");
    int _hover = -1;

    public Level()
    {
        IsSnapToTickEnabled = true; SmallChange = LargeChange = 1; Height = 22; Cursor = Cursors.Hand;
        Template = new ControlTemplate(typeof(Level));
        ValueChanged += (_, _) => InvalidateVisual();
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.4;
    }

    int Count => (int)Maximum;
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new(0, 0, ActualWidth, ActualHeight));
        double w = (ActualWidth - 4 * (Count - 1)) / Count;
        for (int i = 0; i < Count; i++)
            dc.DrawRoundedRectangle(i < Value ? On : i <= _hover ? Hot : Off, null, new(i * (w + 4), 4, w, ActualHeight - 8), 3, 3);
    }

    // À esquerda do primeiro bloco vale zero, quando o mínimo permite.
    int From(Point p) => (int)Math.Clamp(Math.Ceiling(p.X / (ActualWidth / Count) - (p.X < ActualWidth / Count * 0.3 ? 0.3 : 0)), Minimum, Maximum);
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); int v = From(e.GetPosition(this)); Value = v == 1 && Value == 1 && Minimum == 0 ? 0 : v; CaptureMouse(); e.Handled = true; }
    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); e.Handled = true; }
    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        int v = From(e.GetPosition(this));
        if (v - 1 != _hover) { _hover = v - 1; InvalidateVisual(); if (IsMouseCaptured) Value = v; }
    }
    protected override void OnMouseLeave(MouseEventArgs e) { _hover = -1; InvalidateVisual(); }
}
