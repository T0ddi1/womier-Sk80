using System.Windows;
using System.Windows.Controls;
using SK80.App.Controls;
using SK80.Core;

namespace SK80.App.Pages;

/// <param name="Index">Posição na lista completa, que não muda com o filtro.</param>
public sealed record Option(string Name, int Index);

public partial class KeysPage : UserControl, IPage
{
    bool _updating;
    int _kind;
    readonly bool _ready;

    public SendBar Bar => SendKey;

    public KeysPage()
    {
        InitializeComponent();
        Ui.FitStage(this, Stage, 150);
        Board.Caption = k => Layer.TryGetValue(k.Index, out var a) ? Names.Describe(a) : "";
        Board.SelectionChanged += ShowKey;
        SendKey.Work = Store.WriteKeysAndMacros;
        L.Changed += LayerRefresh;
        Loaded += (_, _) => LayerRefresh(); // as macros podem ter mudado
        _ready = true;
    }

    Dictionary<byte, KeyAction> Layer => Base.IsChecked == true ? Store.Current.Normal : Store.Current.Fn;
    KeyDef? Key => Board.Selected.Count == 1 ? KeyLayout.ByIndex[Board.Selected.First()] : null;
    int Chosen => (Value.SelectedItem as Option)?.Index ?? -1;

    void LayerChanged(object s, RoutedEventArgs e) => LayerRefresh();
    internal void LayerRefresh() { ShowKey(); ShowChanges(); SendKey.Dirty = Store.Current.KeysPending; }

    void ShowKey()
    {
        var k = Key;
        bool fn = k?.Hid == KeyLayout.FnHid;
        NoneText.Text = L.T(fn ? "A tecla Fn é fixa. Ela não pode mudar de função." : "Escolha uma tecla no desenho para ver e trocar o que ela faz.");
        None.Visibility = Ui.Show(k is null || fn);
        Form.Visibility = Ui.Show(k is not null && !fn);
        if (k is null || fn) return;
        var a = Layer.GetValueOrDefault(k.Index);
        _updating = true;
        CapText.Text = L.Cap(k.Label);
        _kind = a.A switch { 2 => 1, 3 => 2, 1 => 3, 6 => 4, 5 => 5, _ => 0 };
        ((RadioButton)Kinds.Children[_kind]).IsChecked = true;
        Filter.Text = "";
        Fill(a.A switch
        {
            2 => a.C == 0 ? 0 : 1 + Array.FindIndex(Names.Keys, x => x.Hid == a.C),
            3 => Array.FindIndex(Names.Media, x => x.Usage == (a.B | a.C << 8)),
            1 => Array.FindIndex(Names.Mouse, x => KeyAction.Mouse(x.Action) == a),
            6 => a.B,
            _ => -1,
        });
        var mods = a.A == 2 ? (Mods)a.B : Mods.None;
        Ctrl.IsChecked = (mods & (Mods.LCtrl | Mods.RCtrl)) != 0; Shift.IsChecked = (mods & (Mods.LShift | Mods.RShift)) != 0;
        Alt.IsChecked = (mods & (Mods.LAlt | Mods.RAlt)) != 0; Win.IsChecked = (mods & (Mods.LWin | Mods.RWin)) != 0;
        Mode.SelectedIndex = a.A == 6 ? a.C : 0;
        Times.Text = a is { A: 6, C: 1 } ? a.D.ToString() : "2";
        _updating = false;
        Panels();
    }

    /// <summary>Monta a lista do tipo atual com o filtro e deixa escolhida a opção pedida, se ela aparecer.</summary>
    void Fill(int select)
    {
        IEnumerable<string> names = _kind switch
        {
            1 => Names.Keys.Select(x => L.Cap(x.Name)).Prepend(L.T("Só os modificadores")),
            2 => Names.Media.Select(x => L.T(x.Name)),
            3 => Names.Mouse.Select(x => L.T(x.Name)),
            4 => Store.Current.Macros.Select(m => m.Name),
            _ => [],
        };
        var items = names.Select((n, i) => new Option(n, i)).Where(o => Filter.Text.Length == 0 || o.Name.Contains(Filter.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)).ToList();
        Value.ItemsSource = items;
        Value.SelectedItem = items.FirstOrDefault(o => o.Index == select);
        if (Value.SelectedItem is not null) Value.ScrollIntoView(Value.SelectedItem);
    }

    void Filtered(object s, TextChangedEventArgs e)
    {
        if (!_ready || _updating) return;
        _updating = true;
        var a = Key is { } k ? Layer.GetValueOrDefault(k.Index) : default;
        Fill(a.A == 2 ? a.C == 0 ? 0 : 1 + Array.FindIndex(Names.Keys, x => x.Hid == a.C) : -1);
        _updating = false;
    }

    void Panels()
    {
        bool any = Store.Current.Macros.Count > 0;
        ModsPanel.Visibility = Filter.Visibility = Ui.Show(_kind == 1);
        Value.Visibility = Ui.Show(_kind is 1 or 2 or 3 || _kind == 4 && any);
        MacroPanel.Visibility = Ui.Show(_kind == 4 && any);
        NoMacro.Visibility = Ui.Show(_kind == 4 && !any);
        TimesRow.Visibility = Ui.Show(Mode.SelectedIndex == 1);
        Plain.Visibility = Ui.Show(_kind is 0 or 5);
        Plain.Text = L.T(_kind == 0 ? "A tecla faz o que está impresso nela." : "A tecla não faz nada quando apertada.");
        var now = Key is { } k ? Names.Describe(Layer.GetValueOrDefault(k.Index)) : "";
        Now.Text = now.Length > 0 ? now : L.T("Função de fábrica");
    }

    void ShowChanges()
    {
        Board.InvalidateVisual();
        Changes.Children.Clear();
        foreach (var k in KeyLayout.Keys.Where(k => Layer.ContainsKey(k.Index)))
        {
            var what = Names.Describe(Layer[k.Index]);
            var text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis };
            text.Inlines.Add(new System.Windows.Documents.Run(L.Cap(k.Label)) { FontFamily = (System.Windows.Media.FontFamily)FindResource("Display") });
            text.Inlines.Add(new System.Windows.Documents.Run("   " + what) { Foreground = Ui.Brush("Dim") });
            var go = new Button { Content = text, Margin = new(0, 0, 0, 0) };
            go.Click += (_, _) => { Board.Selected.Clear(); Board.Selected.Add(k.Index); Board.InvalidateVisual(); ShowKey(); };
            var undo = new Button { Style = (Style)FindResource("Quiet"), Padding = new(7, 0, 7, 0), ToolTip = L.T("Voltar esta tecla ao de fábrica") };
            Ui.SetIcon(undo, Ui.Icon("Close"));
            System.Windows.Automation.AutomationProperties.SetName(undo, $"{L.T("Voltar esta tecla ao de fábrica")}: {L.Cap(k.Label)}");
            undo.Click += (_, _) => { Layer.Remove(k.Index); Store.SaveKeys(); LayerRefresh(); };
            Changes.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 10, 8), Children = { go, undo } });
        }
        int n = Changes.Children.Count;
        ChangesTitle.Text = n == 0 ? L.T("Nenhuma tecla trocada aqui") : n == 1 ? L.T("1 tecla trocada") : L.F("{0} teclas trocadas", n);
        NoChanges.Visibility = Ui.Show(n == 0);
        ResetButton.Visibility = Ui.Show(Store.Current.Normal.Count + Store.Current.Fn.Count > 0);
    }

    void KindChanged(object s, RoutedEventArgs e)
    {
        if (!_ready || _updating) return;
        _updating = true;
        _kind = int.Parse((string)((RadioButton)s).Tag);
        Filter.Text = "";
        Fill(_kind == 1 ? 1 : 0);
        Mode.SelectedIndex = Math.Max(0, Mode.SelectedIndex);
        _updating = false;
        Edited(s, e);
    }

    void Edited(object s, RoutedEventArgs e)
    {
        if (!_ready || _updating || Key is not { } k) return;
        int v = Chosen;
        var a = KeyAction.Default;
        if (_kind == 5) a = KeyAction.Disabled;
        else if (v >= 0)
            a = _kind switch
            {
                1 => Combo(v),
                2 => KeyAction.Media(Names.Media[v].Usage),
                3 => KeyAction.Mouse(Names.Mouse[v].Action),
                4 => KeyAction.Macro(v, (MacroMode)Math.Max(0, Mode.SelectedIndex), int.TryParse(Times.Text, out int n) ? n : 1),
                _ => KeyAction.Default,
            };
        // Com o filtro escondendo a tecla escolhida, mexer nos modificadores não pode apagar a ação.
        else if (_kind == 1 && Layer.TryGetValue(k.Index, out var old) && old.A == 2)
            a = Combo(old.C == 0 ? 0 : 1 + Array.FindIndex(Names.Keys, x => x.Hid == old.C));
        if (a != Layer.GetValueOrDefault(k.Index))
        {
            if (a == KeyAction.Default) Layer.Remove(k.Index); else Layer[k.Index] = a;
            Store.SaveKeys();
            SendKey.Dirty = true;
        }
        Panels();
        ShowChanges();
    }

    KeyAction Combo(int v)
    {
        var m = (Ctrl.IsChecked == true ? Mods.LCtrl : 0) | (Shift.IsChecked == true ? Mods.LShift : 0) | (Alt.IsChecked == true ? Mods.LAlt : 0) | (Win.IsChecked == true ? Mods.LWin : 0);
        if (v == 0) return m == 0 ? KeyAction.Default : new(2, (byte)m, 0, 0);
        return KeyAction.Key(Names.Keys[v - 1].Hid, m);
    }

    void GoMacros(object s, RoutedEventArgs e) => ((MainWindow)Window.GetWindow(this)).Show(3);

    async void Reset(object s, RoutedEventArgs e)
    {
        if (!await MainWindow.Ask(L.T("Voltar todas as teclas ao de fábrica?"), L.T("As trocas das duas camadas, normal e com Fn, são apagadas daqui. Para o teclado também voltar, grave em seguida."), L.T("Voltar tudo"))) return;
        Store.Current.Normal.Clear(); Store.Current.Fn.Clear();
        Store.SaveKeys();
        LayerRefresh();
    }
}
