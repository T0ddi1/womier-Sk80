using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SK80.App.Controls;
using SK80.Core;

namespace SK80.App.Pages;

/// <summary>Um passo como aparece na lista, com a pausa desenhada em escala.</summary>
public sealed record StepRow(Geometry Icon, string Verb, string What, double Bar, string Pause);

public partial class MacrosPage : UserControl, IPage
{
    readonly Stopwatch _clock = new();
    bool _recording, _updating;
    readonly bool _ready;

    public MacrosPage()
    {
        InitializeComponent();
        SendKey.Work = () => { Stop(); return Store.WriteKeysAndMacros(); };
        Loaded += (_, _) => { SendKey.Dirty = Store.Current.KeysPending; ShowUse(); };
        Unloaded += (_, _) => Stop();
        L.Changed += () => { ShowPad(); if (Current is not null) { ShowSteps(Steps.SelectedIndex); ShowUse(); } };
        _ready = true;
        Refill(0);
        ShowPad();
    }

    public SendBar Bar => SendKey;
    internal bool Recording => _recording;

    void Keep() { Store.SaveKeys(); SendKey.Dirty = true; }

    Macro? Current => Items.SelectedIndex >= 0 ? Store.Current.Macros[Items.SelectedIndex] : null;

    void Refill(int select)
    {
        _updating = true;
        Items.Items.Clear();
        foreach (var m in Store.Current.Macros) Items.Items.Add(m.Name);
        Items.SelectedIndex = Math.Min(select, Items.Items.Count - 1);
        _updating = false;
        ShowMacro();
    }

    void Selected(object s, SelectionChangedEventArgs e) { if (!_updating) { Stop(); ShowMacro(); } }

    void ShowMacro()
    {
        var m = Current;
        Form.Visibility = Ui.Show(m is not null);
        Empty.Visibility = Ui.Show(m is null);
        Side.Visibility = Ui.Show(m is not null);
        if (m is null) return;
        ShowUse();
        _updating = true;
        NameBox.Text = m.Name;
        _updating = false;
        ShowSteps(-1);
    }

    static StepRow Row(MacroEvent e)
    {
        var (verb, what) = Names.Describe(e);
        // Escala de raiz: uma pausa de 20 ms ainda aparece ao lado de uma de 2 segundos.
        return new(Ui.Icon(e.Kind is MacroEventKind.KeyDown or MacroEventKind.MouseDown ? "Down" : "Up"), verb, what, Math.Min(260, Math.Sqrt(e.DelayAfterMs) * 6), e.DelayAfterMs > 0 ? $"{e.DelayAfterMs} ms" : "");
    }

    void ShowSteps(int select)
    {
        _updating = true;
        Steps.Items.Clear();
        foreach (var e in Current!.Events) Steps.Items.Add(Row(e));
        Steps.SelectedIndex = Math.Min(select, Steps.Items.Count - 1);
        _updating = false;
        ShowStep();
    }

    void ShowTotals()
    {
        var all = Current?.Events ?? [];
        StepsTitle.Text = all.Count switch { 0 => L.T("Nenhum passo ainda"), 1 => L.T("1 passo"), var n => L.F("{0} passos", n) };
        StepsTotal.Text = all.Count == 0 ? "" : L.F("{0} s no total", (all.Sum(e => (long)e.DelayAfterMs) / 1000.0).ToString("0.00"));
    }

    /// <summary>Quais teclas tocam a macro aberta.</summary>
    void ShowUse()
    {
        int i = Items.SelectedIndex;
        var keys = KeyLayout.Keys.SelectMany(k => new[] { (Store.Current.Normal, L.Cap(k.Label)), (Store.Current.Fn, "Fn + " + L.Cap(k.Label)) }.Where(x => x.Item1.TryGetValue(k.Index, out var a) && a.A == 6 && a.B == i).Select(x => x.Item2)).ToList();
        UsedBy.Text = keys.Count == 0 ? L.T("Nenhuma tecla toca esta macro ainda.") : string.Join(", ", keys);
    }

    void FixedChanged(object s, RoutedEventArgs e) => FixedRow.IsEnabled = Fixed.IsChecked == true;
    void GoKeys(object s, RoutedEventArgs e) => ((MainWindow)Window.GetWindow(this)).Show(2);
    void StepKey(object s, KeyEventArgs e) { if (e.Key == Key.Delete) { DeleteStep(s, e); e.Handled = true; } }

    void StepSelected(object s, SelectionChangedEventArgs e) { if (!_updating) ShowStep(); }

    void ShowStep()
    {
        _updating = true;
        int i = Steps.SelectedIndex;
        StepForm.Visibility = Ui.Show(i >= 0); StepHint.Visibility = Ui.Show(i < 0);
        StepTitle.Text = i >= 0 ? L.F("Passo {0}", i + 1) : L.T("Passo");
        StepMs.Text = i >= 0 ? Current!.Events[i].DelayAfterMs.ToString() : "";
        ShowTotals();
        _updating = false;
    }

    void StepEdited(object s, TextChangedEventArgs e)
    {
        int i = Steps.SelectedIndex;
        if (!_ready || _updating || i < 0 || !int.TryParse(StepMs.Text, out int ms) || ms is < 0 or > 65535) return;
        Current!.Events[i] = Current.Events[i] with { DelayAfterMs = ms };
        _updating = true;
        Steps.Items[i] = Row(Current.Events[i]); Steps.SelectedIndex = i;
        _updating = false;
        ShowTotals();
        Keep();
    }

    void DeleteStep(object s, RoutedEventArgs e)
    {
        int i = Steps.SelectedIndex;
        if (i < 0) return;
        Current!.Events.RemoveAt(i);
        Keep();
        ShowSteps(i);
    }

    void New(object s, RoutedEventArgs e)
    {
        if (Store.Current.Macros.Count >= Packets.MaxMacros) { MainWindow.Say(L.Cap($"O teclado guarda no máximo {Packets.MaxMacros} macros."), error: true); return; }
        Store.Current.Macros.Add(new() { Name = $"{L.T("Macro")} {Store.Current.Macros.Count + 1}" });
        Keep();
        Refill(Store.Current.Macros.Count - 1);
    }

    async void Delete(object s, RoutedEventArgs e)
    {
        int i = Items.SelectedIndex;
        if (!await MainWindow.Ask(L.F("Apagar “{0}”?", Current!.Name), L.T("As teclas que tocam esta macro voltam à função de fábrica."), L.T("Apagar macro"))) return;
        Stop();
        Store.DeleteMacro(i);
        Keep();
        Refill(i);
    }

    void Renamed(object s, TextChangedEventArgs e)
    {
        if (!_ready || _updating || Current is not { } m || string.IsNullOrWhiteSpace(NameBox.Text)) return;
        m.Name = NameBox.Text.Trim();
        int i = Items.SelectedIndex;
        _updating = true;
        Items.Items[i] = m.Name; Items.SelectedIndex = i;
        _updating = false;
        Keep();
    }

    void Record(object s, RoutedEventArgs e)
    {
        if (_recording) { Stop(); return; }
        _before = [.. Current!.Events];
        Current.Events.Clear();
        ShowSteps(-1);
        _recording = true;
        _clock.Reset();
        Pad.Focus();
        ShowPad();
    }

    List<MacroEvent> _before = [];

    void Stop()
    {
        if (!_recording) return;
        _recording = false;
        if (Current is { Events.Count: 0 } empty)
        {
            // Nada foi digitado: os passos de antes continuam valendo.
            empty.Events.AddRange(_before);
            ShowPad(); ShowSteps(-1);
            return;
        }
        if (Current is { } m && Fixed.IsChecked == true && int.TryParse(FixedMs.Text, out int ms))
            for (int i = 0; i < m.Events.Count; i++) m.Events[i] = m.Events[i] with { DelayAfterMs = Math.Clamp(ms, 10, 65535) };
        Keep();
        ShowPad();
        if (Current is not null) ShowSteps(-1);
    }

    void ShowPad()
    {
        PadTitle.Text = L.T(_recording ? "Capturando" : "Captura");
        PadText.Text = L.T(_recording ? "Digite a sequência. Cliques dentro desta área também contam." : "Uma captura nova substitui os passos atuais.");
        RecordButton.Content = L.T(_recording ? "Parar" : "Capturar");
        Ui.SetIcon(RecordButton, Ui.Icon(_recording ? "Stop" : "Record"));
        Pad.BorderBrush = _recording ? Ui.Brush("Bone") : Brushes.Transparent;
    }

    void Add(MacroEventKind kind, byte code)
    {
        var events = Current!.Events;
        if (events.Count > 0 && _clock.IsRunning)
            events[^1] = events[^1] with { DelayAfterMs = (int)Math.Clamp(_clock.ElapsedMilliseconds, 10, 65535) };
        _clock.Restart();
        events.Add(new(kind, code, 0));
        ShowSteps(events.Count - 1);
        Steps.ScrollIntoView(Steps.Items[^1]);
    }

    // A propriedade ScanCode existe no WPF, mas não é pública.
    static readonly PropertyInfo? ScanCode = typeof(KeyEventArgs).GetProperty("ScanCode", BindingFlags.Instance | BindingFlags.NonPublic);

    static byte ToHid(KeyEventArgs e)
    {
        byte byPlace = ScanCode?.GetValue(e) is int scan && !(bool)(typeof(KeyEventArgs).GetProperty("IsExtendedKey", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(e) ?? false) ? Names.FromScanCode(scan) : (byte)0;
        return byPlace != 0 ? byPlace : Names.FromVirtualKey(KeyInterop.VirtualKeyFromKey(e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key == Key.DeadCharProcessed ? e.DeadCharProcessedKey : e.Key));
    }

    void PadKeyDown(object s, KeyEventArgs e) => PadKey(e, MacroEventKind.KeyDown);
    void PadKeyUp(object s, KeyEventArgs e) => PadKey(e, MacroEventKind.KeyUp);

    void PadKey(KeyEventArgs e, MacroEventKind kind)
    {
        if (!_recording) return;
        e.Handled = true;
        byte hid = ToHid(e);
        if (hid == 0 || e.IsRepeat) return;
        // Ignora soltar uma tecla que não foi apertada durante a gravação.
        if (kind == MacroEventKind.KeyUp && Current!.Events.LastOrDefault(x => x.Code == hid && x.Kind is MacroEventKind.KeyDown or MacroEventKind.KeyUp)?.Kind != MacroEventKind.KeyDown) return;
        Add(kind, hid);
    }

    static byte Button(MouseButton b) => b switch { MouseButton.Left => 1, MouseButton.Right => 2, MouseButton.Middle => 4, _ => 0 };
    bool OnRecordButton(MouseEventArgs e) => RecordButton.IsMouseOver;

    void PadMouseDown(object s, MouseButtonEventArgs e)
    {
        if (!_recording || OnRecordButton(e) || Button(e.ChangedButton) == 0) return;
        e.Handled = true;
        Add(MacroEventKind.MouseDown, Button(e.ChangedButton));
    }

    void PadMouseUp(object s, MouseButtonEventArgs e)
    {
        if (!_recording || OnRecordButton(e) || Button(e.ChangedButton) == 0) return;
        if (!Current!.Events.Any(x => x.Kind == MacroEventKind.MouseDown && x.Code == Button(e.ChangedButton))) return;
        e.Handled = true;
        Add(MacroEventKind.MouseUp, Button(e.ChangedButton));
    }

    void PadLost(object s, KeyboardFocusChangedEventArgs e) { if (e.NewFocus != RecordButton) Stop(); }
}
