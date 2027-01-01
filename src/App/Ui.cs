using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SK80.App;

/// <summary>Propriedades extras que os estilos do tema leem.</summary>
public static class Ui
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached("Icon", typeof(Geometry), typeof(Ui));
    public static Geometry? GetIcon(DependencyObject o) => (Geometry?)o.GetValue(IconProperty);
    public static void SetIcon(DependencyObject o, Geometry? v) => o.SetValue(IconProperty, v);

    /// <summary>Texto que aparece num campo vazio.</summary>
    public static readonly DependencyProperty PromptProperty = DependencyProperty.RegisterAttached("Prompt", typeof(string), typeof(Ui), new("") );
    public static string GetPrompt(DependencyObject o) => (string)o.GetValue(PromptProperty);
    public static void SetPrompt(DependencyObject o, string v) => o.SetValue(PromptProperty, v);

    public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);
    public static Geometry Icon(string key) => (Geometry)Application.Current.FindResource("I." + key);
    public static Visibility Show(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
    public static SolidColorBrush Frozen(string hex) => Frozen((Color)ColorConverter.ConvertFromString(hex));
    public static SolidColorBrush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    /// <summary>Entrada curta de um elemento. Respeita quem desligou as animações no Windows.</summary>
    public static void Enter(UIElement e, double dy, int ms = 150)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var t = new TranslateTransform(); e.RenderTransform = t;
        e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { FillBehavior = FillBehavior.Stop });
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
    }

    /// <summary>Limita a largura da área do teclado para sobrar ao menos <paramref name="below"/> de altura embaixo dele, mesmo em janelas largas e baixas.</summary>
    public static void FitStage(FrameworkElement page, FrameworkElement stage, double below) =>
        page.SizeChanged += (_, e) => stage.MaxWidth = Math.Max(600, (e.NewSize.Height - 42 - 28 - 40 - below) * 684 / 282);
}
