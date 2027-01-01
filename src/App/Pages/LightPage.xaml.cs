using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SK80.App.Controls;
using SK80.Core;

namespace SK80.App.Pages;

public sealed record EffectItem(string Key, Core.Effect Effect) { public string Name => L.T(Key); }

public partial class LightPage : UserControl, IPage
{
    static readonly EffectItem[] Items = [new("Por tecla", Core.Effect.PorTecla), .. Names.Effects.Select(e => new EffectItem(e.Name, e.Effect))];
    readonly Dictionary<byte, Rgb> _colors = new(Store.Current.Colors);
    readonly DispatcherTimer _draw = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    readonly DispatcherTimer _live = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly Stopwatch _clock = new();
    LightSim.Look _look = new(Core.Effect.Fixo, Rgb.Black, false, 5, 3);
    double _time = 1.9;
    bool _busy;
    readonly bool _ready;

    public SendBar Bar => SendKey;

    public LightPage()
    {
        InitializeComponent();
        Ui.FitStage(this, Stage, 270);
        var l = Store.Current.Lighting;
        L.Changed += () => { Effects.Items.Refresh(); Refresh(); };
        for (int i = 0; i < 4; i++) System.Windows.Automation.AutomationProperties.SetName(Directions.Children[i], $"{i + 1}");
        Effects.ItemsSource = Items;
        Effects.SelectedIndex = Math.Max(0, Array.FindIndex(Items, e => e.Effect == l.Effect));
        Random.IsChecked = l.RandomColor;
        Picker.Value = l.Color;
        Bright.Value = l.Effect == Core.Effect.PorTecla ? Store.Current.ColorBrightness : l.Brightness;
        Speed.Value = l.Speed;
        ((RadioButton)Directions.Children[Math.Clamp(l.Direction, 0, 3)]).IsChecked = true;
        Board.Light = k => LightSim.At(_look, (k.X + k.W / 2.0 - 66) / 668, (k.Y - 23) / 229.0, k.Index, _time);
        Board.SelectionChanged += () =>
        {
            if (Board.Selected.Count == 1 && _colors.TryGetValue(Board.Selected.First(), out var c)) Picker.Value = c;
            Refresh();
        };
        Picker.ColorChanged += () =>
        {
            if (PerKey) foreach (var i in Board.Selected) _colors[i] = Picker.Value;
            Refresh();
        };
        _draw.Tick += (_, _) => { _time += _clock.Elapsed.TotalSeconds; _clock.Restart(); Board.InvalidateVisual(); };
        _live.Tick += async (_, _) => await ShowLive();
        Loaded += (_, _) => { Refresh(); };
        Unloaded += (_, _) => { _draw.Stop(); _live.Stop(); Live.IsChecked = false; };
        Bright.ValueChanged += (_, _) => Changed(this, new()); Speed.ValueChanged += (_, _) => Changed(this, new());
        SendKey.Work = Apply;
        _ready = true;
        Refresh();
    }

    Core.Effect Chosen => Items[Math.Max(0, Effects.SelectedIndex)].Effect;
    bool PerKey => Chosen == Core.Effect.PorTecla;
    Lighting Current => new(Chosen, Picker.Value, Random.IsChecked == true, (int)Bright.Value, (int)Speed.Value, Math.Max(0, Directions.Children.Cast<RadioButton>().ToList().FindIndex(r => r.IsChecked == true)));

    void Changed(object s, RoutedEventArgs e) { if (_ready) Refresh(); }

    void Refresh()
    {
        var l = Current;
        bool off = Chosen == Core.Effect.Desligado, still = off || PerKey || Chosen == Core.Effect.Fixo;
        Title.Text = Items[Math.Max(0, Effects.SelectedIndex)].Name;
        Note.Text = PerKey ? Board.Selected.Count switch { 0 => L.T("Clique numa tecla ou arraste por cima de várias"), 1 => L.T("1 tecla escolhida"), var n => L.F("{0} teclas escolhidas", n) } : off ? "" : L.T("Simulação aproximada");
        Tools.Visibility = Live.Visibility = Ui.Show(PerKey);
        Board.Interactive = PerKey;
        if (!PerKey) { Board.Selected.Clear(); if (Live.IsChecked == true) { Live.IsChecked = false; _live.Stop(); } }
        Options.IsEnabled = !off; Options.Opacity = off ? 0.35 : 1;
        Motion.Visibility = Ui.Show(!still);
        Random.Visibility = RandomText.Visibility = Ui.Show(!PerKey);
        Picker.Visibility = Ui.Show(PerKey || !l.RandomColor);
        ColorHead.Margin = new(0, 0, 0, Picker.Visibility == Visibility.Visible ? 12 : 22);
        BrightText.Text = $"{l.Brightness}"; SpeedText.Text = $"{l.Speed}";
        _look = new(Chosen, l.Color, l.RandomColor, l.Brightness, l.Speed, _colors);
        EffectThumb.SetLook(l.Color, l.RandomColor, _colors);
        SetLed(l);
        var saved = Store.Current;
        SendKey.Dirty = PerKey
            ? saved.Lighting.Effect != Core.Effect.PorTecla || saved.ColorBrightness != l.Brightness || _colors.Count != saved.Colors.Count || _colors.Any(c => !saved.Colors.TryGetValue(c.Key, out var v) || v != c.Value)
            : off ? saved.Lighting.Effect != Core.Effect.Desligado : saved.Lighting != l;
        bool moving = !still || Chosen == Core.Effect.Fixo && l.RandomColor;
        if (moving && IsLoaded && SystemParameters.ClientAreaAnimation) { _clock.Restart(); _draw.Start(); } else _draw.Stop();
        Board.InvalidateVisual();
    }

    /// <summary>A navegação acende com a cor da luz escolhida.</summary>
    public static void SetLed(Lighting l)
    {
        Brush b;
        if (l.Effect == Core.Effect.PorTecla || l.RandomColor || l.Effect is Core.Effect.Espectro or Core.Effect.Colorido or Core.Effect.Rolagem)
        {
            var g = new LinearGradientBrush { EndPoint = new(1, 0) };
            for (int i = 0; i <= 5; i++) g.GradientStops.Add(new(ColorPicker.ToColor(ColorPicker.FromHsv(i * 60, 0.85, 1)), i / 5.0));
            g.Freeze(); b = g;
        }
        else b = l.Effect == Core.Effect.Desligado || l.Brightness == 0 || l.Color.R + l.Color.G + l.Color.B < 60 ? Ui.Brush("Faint") : Ui.Frozen(ColorPicker.ToColor(l.Color));
        Application.Current.Resources["Led"] = b;
    }

    void Select(IEnumerable<KeyDef> keys)
    {
        Board.Selected.Clear();
        foreach (var k in keys) Board.Selected.Add(k.Index);
        Refresh();
    }

    void All(object s, RoutedEventArgs e) => Select(KeyLayout.Keys);
    void Letters(object s, RoutedEventArgs e) => Select(KeyLayout.Keys.Where(k => k.Hid is >= 4 and <= 0x1D));
    internal void Wasd(object s, RoutedEventArgs e) => Select(KeyLayout.Keys.Where(k => k.Hid is 0x1A or 0x04 or 0x16 or 0x07));

    void Rainbow(object s, RoutedEventArgs e)
    {
        foreach (var k in KeyLayout.Keys) _colors[k.Index] = ColorPicker.FromHsv((k.X + k.W / 2 - 72) / 660.0 * 300, 1, 1);
        Refresh();
    }

    void LiveChanged(object s, RoutedEventArgs e) { if (Live.IsChecked == true) _live.Start(); else _live.Stop(); }

    /// <summary>Reenvia sempre, porque o modo ao vivo não fica gravado.</summary>
    async Task ShowLive()
    {
        if (_busy || SendBar.Sending) return;
        _busy = true;
        var copy = new Dictionary<byte, Rgb>(_colors);
        try { await Device.Run(k => k.ShowColors(copy)); }
        catch (KeyboardException x) { _live.Stop(); Live.IsChecked = false; MainWindow.Say(L.Cap(x.Message), error: true); }
        finally { _busy = false; }
    }

    async void Read(object s, RoutedEventArgs e) => await MainWindow.Send(ReadButton, "Cores copiadas do teclado.", async () =>
    {
        foreach (var (i, c) in await Device.Run(k => k.ReadColors())) _colors[i] = c;
        Refresh();
    });

    async Task Apply()
    {
        _live.Stop(); Live.IsChecked = false;
        var l = Current;
        var copy = new Dictionary<byte, Rgb>(_colors);
        if (PerKey)
        {
            await Device.Run(k => k.SaveColors(copy, l.Brightness));
            Store.Current.Colors = copy; Store.Current.ColorBrightness = l.Brightness;
        }
        else await Device.Run(k => k.SetLighting(l));
        Store.Current.Lighting = l;
        Store.Save();
    }
}
