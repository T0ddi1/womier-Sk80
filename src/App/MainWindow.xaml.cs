using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using SK80.App.Controls;
using SK80.App.Pages;
using SK80.Core;

namespace SK80.App;

public partial class MainWindow : Window
{
    readonly UserControl?[] _pages = new UserControl?[5];
    readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly DispatcherTimer _toast = new() { Interval = TimeSpan.FromSeconds(6) };
    TaskCompletionSource<bool>? _answer;
    IInputElement? _focusBefore;

    public MainWindow()
    {
        InitializeComponent();
        LightPage.SetLed(Store.Current.Lighting);
        Link.Changed += ShowLink;
        L.Changed += ShowLanguage;
        ShowLanguage();
        _watch.Tick += async (_, _) => await Link.Check();
        _toast.Tick += (_, _) => HideToast(this, null);
        Loaded += async (_, _) => { _watch.Start(); await Link.Check(); };
        // Maximizada, a janela do Windows passa um pouco das bordas da tela.
        StateChanged += (_, _) =>
        {
            bool max = WindowState == WindowState.Maximized;
            Root.Margin = new(max ? 7 : 0);
            Ui.SetIcon(MaxButton, Ui.Icon(max ? "Restore" : "Max"));
            MaxButton.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, L.T(max ? "Restaurar" : "Maximizar"));
        };
        Closing += (_, e) => { if (SendBar.Sending) { e.Cancel = true; Say(L.T("Espere o envio terminar para fechar."), error: true); } };
        PreviewKeyDown += Shortcuts;
        Show(0);
    }

    void ShowLanguage()
    {
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Culture.IetfLanguageTag); // escolhe o desenho certo dos ideogramas
        ShowLink();
    }

    void ShowLink()
    {
        if (!Link.Known) return;
        Dot.Fill = Ui.Brush(!Link.Present ? "Danger" : Link.Rival ? "Warn" : "Good");
        Status.Text = L.T(!Link.Present ? "SK80 não encontrado" : Link.Rival ? "Programa da Womier aberto" : "SK80 conectado");
    }

    void Go(object sender, RoutedEventArgs e) => Show(int.Parse((string)((RadioButton)sender).Tag));

    public void Show(int i)
    {
        ((RadioButton)Nav.Children[i]).IsChecked = true;
        var page = _pages[i] ??= i switch { 0 => new ScreenPage(), 1 => new LightPage(), 2 => new KeysPage(), 3 => new MacrosPage(), _ => new SettingsPage() };
        if (Host.Content == page) return;
        Host.Content = page;
        Ui.Enter(page, 6);
    }

    async void Shortcuts(object s, KeyEventArgs e)
    {
        if (Dialog.Visibility == Visibility.Visible) { if (e.Key == Key.Escape) { Close(false); e.Handled = true; } return; }
        if (System.Windows.Input.Keyboard.Modifiers != ModifierKeys.Control || Host.Content is MacrosPage { Recording: true }) return;
        if (e.Key is >= Key.D1 and <= Key.D5) { Show(e.Key - Key.D1); e.Handled = true; }
        else if (e.Key == Key.Enter && Host.Content is IPage p) { e.Handled = true; await p.Bar.Run(); }
    }

    void Minimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Maximize(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void CloseClick(object s, RoutedEventArgs e) => Close();

    void HideToast(object s, RoutedEventArgs? e) { _toast.Stop(); Toast.Visibility = Visibility.Collapsed; }

    public static void Say(string text, bool error = false)
    {
        if (Application.Current.MainWindow is not MainWindow w) return;
        w.ToastText.Text = text;
        w.ToastIcon.Data = Ui.Icon(error ? "Warn" : "Check");
        w.Toast.Visibility = Visibility.Visible;
        Ui.Enter(w.Toast, 14, 180);
        w._toast.Stop();
        if (!error) w._toast.Start(); // erros ficam até a pessoa fechar ou outra mensagem chegar
    }

    /// <summary>Pergunta antes de algo que não dá para desfazer.</summary>
    public static Task<bool> Ask(string title, string text, string yes)
    {
        var w = (MainWindow)Application.Current.MainWindow;
        w._answer?.TrySetResult(false);
        w._answer = new();
        w._focusBefore = System.Windows.Input.Keyboard.FocusedElement;
        w.DialogTitle.Text = title; w.DialogText.Text = text; w.DialogYes.Content = yes;
        w.Dialog.Visibility = Visibility.Visible;
        KeyboardNavigation.SetTabNavigation(w.Dialog, KeyboardNavigationMode.Cycle);
        Ui.Enter(w.DialogBox, 10);
        w.DialogNo.Focus();
        return w._answer.Task;
    }

    void DialogClick(object s, RoutedEventArgs e) => Close(s == DialogYes);
    void Close(bool yes) { Dialog.Visibility = Visibility.Collapsed; _focusBefore?.Focus(); _answer?.TrySetResult(yes); }

    /// <summary>Envio curto fora da ação principal da página: trava o botão e avisa o resultado.</summary>
    public static async Task<bool> Send(Button button, string done, Func<Task> work)
    {
        var label = System.Windows.Data.BindingOperations.GetBinding(button, ContentProperty);
        button.IsEnabled = false;
        button.Content = L.T("Aguarde");
        Device.Unconfirmed = 0;
        try
        {
            await work();
            if (Device.Unconfirmed == 0) Say(L.T(done));
            else Say(L.T("Enviado, mas o teclado não confirmou tudo. Veja se mudou; se não, envie de novo."), error: true);
            return true;
        }
        catch (Exception e) when (e is KeyboardException or IOException or UnauthorizedAccessException) { Say(L.Cap(e.Message), error: true); return false; }
        finally { button.SetBinding(ContentProperty, label!); button.IsEnabled = true; }
    }
}
