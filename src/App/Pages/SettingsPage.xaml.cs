using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using SK80.App.Controls;
using SK80.Core;

namespace SK80.App.Pages;

public partial class SettingsPage : UserControl, IPage
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "SK80 Studio";
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public SendBar Bar => SendKey;

    public SettingsPage()
    {
        InitializeComponent();
        var s = Store.Current.Settings;
        Check(Sleep, s.SleepOption); Check(Response, s.ResponseTime - 1);
        FnToggle.IsChecked = s.FnToggles; Game.IsChecked = s.GameMode;
        NoWin.IsChecked = s.BlockWin; NoAltTab.IsChecked = s.BlockAltTab; NoAltF4.IsChecked = s.BlockAltF4;
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) Auto.IsChecked = k?.GetValue(RunName) is not null;
        foreach (var (code, name) in L.All) Languages.Items.Add(new ComboBoxItem { Content = name, Tag = code });
        Languages.SelectedIndex = Array.FindIndex(L.All, x => x.Code == L.Code);
        Languages.SelectionChanged += (_, _) => { Store.Current.Language = (string)((ComboBoxItem)Languages.SelectedItem).Tag; Store.Save(); L.Use(Store.Current.Language); };
        L.Changed += () => { ShowTime(); ShowLink(); };
        _tick.Tick += (_, _) => ShowTime();
        Loaded += (_, _) => { ShowTime(); _tick.Start(); Link.Changed += ShowLink; ShowLink(); };
        Unloaded += (_, _) => { _tick.Stop(); Link.Changed -= ShowLink; };
        SendKey.Work = Save;
        Changed(this, new());
    }

    static void Check(Panel p, int i) => ((RadioButton)p.Children[Math.Clamp(i, 0, p.Children.Count - 1)]).IsChecked = true;
    static int Checked(Panel p) => p.Children.Cast<RadioButton>().ToList().FindIndex(r => r.IsChecked == true);

    KeyboardSettings Current => new(Game.IsChecked == true, NoAltTab.IsChecked == true, NoAltF4.IsChecked == true, NoWin.IsChecked == true, FnToggle.IsChecked == true, Checked(Sleep), Checked(Response) + 1);

    void ShowTime()
    {
        var n = DateTime.Now;
        Time.Text = n.ToString("HH:mm:ss");
        Date.Text = L.Code is "zh" or "ja" or "ko" ? n.ToString("M", L.Culture) + " " + n.ToString("dddd", L.Culture) : n.ToString("dddd", L.Culture) + ", " + n.ToString("M", L.Culture);
    }

    void ShowLink()
    {
        LinkText.Text = L.T(Link.Present ? "Conectado pelo cabo" : "Não encontrado");
        RivalText.Text = L.T(Link.Rival ? "Aberto" : "Fechado");
    }

    void Changed(object s, RoutedEventArgs e)
    {
        GamePanel.IsEnabled = Game.IsChecked == true;
        SendKey.Dirty = Current != Store.Current.Settings;
    }

    void AutoChanged(object s, RoutedEventArgs e)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (Auto.IsChecked == true) k.SetValue(RunName, $"\"{Environment.ProcessPath}\" --acertar-relogio");
        else k.DeleteValue(RunName, false);
    }

    async void Clock(object s, RoutedEventArgs e) => await MainWindow.Send(ClockButton, "Relógio acertado.", () => Device.Run(k => k.SyncClock(DateTime.Now)));

    async Task Save()
    {
        var v = Current;
        await Device.Run(k => k.SetSettings(v));
        Store.Current.Settings = v;
        Store.Save();
    }
}
