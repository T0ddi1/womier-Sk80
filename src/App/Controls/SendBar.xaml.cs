using System.Windows;
using System.Windows.Controls;
using SK80.Core;

namespace SK80.App.Controls;

/// <summary>A tecla Enter de cada página: diz se há algo por gravar, grava, mostra o andamento e o resultado no mesmo lugar.</summary>
public partial class SendBar : UserControl
{
    Func<string>? _result; string _resultIcon = "Check", _resultBrush = "Good";
    bool _dirty, _ready = true;

    public SendBar()
    {
        InitializeComponent();
        Loaded += (_, _) => { Link.Changed += Show; L.Changed += Show; Show(); };
        Unloaded += (_, _) => { Link.Changed -= Show; L.Changed -= Show; };
    }

    /// <summary>Há um envio em andamento em alguma página.</summary>
    public static bool Sending { get; private set; }

    // Os textos ficam guardados em português e são traduzidos ao aparecer.
    public string Label { get; set; } = "";
    public string Done { get; set; } = "Gravado no teclado";
    public string Waiting { get; set; } = "Mudanças por gravar";
    public string Rest { get; set; } = "Sem mudanças";
    public Func<Task>? Work { get; set; }

    /// <summary>Há mudanças que o teclado ainda não recebeu.</summary>
    public bool Dirty { get => _dirty; set { _dirty = value; if (value) _result = null; Show(); } }
    /// <summary>Falso quando ainda falta algo para poder enviar, como uma imagem.</summary>
    public bool Ready { get => _ready; set { _ready = value; Show(); } }

    /// <summary>Andamento de 0 a 1.</summary>
    public double Progress
    {
        set { Fill.Width = Math.Max(0, Go.ActualWidth * value); Percent.Text = value > 0 ? L.F("Enviando {0}%", Math.Round(value * 100)) : L.T("Enviando"); }
    }

    void Show()
    {
        Caption.Text = L.T(Label);
        if (Sending && Busy.Visibility == Visibility.Visible) return;
        Go.IsEnabled = !Sending && _ready && Link.Blocked is null;
        Go.Tag = _dirty ? null : "calma"; // sem nada por gravar, a tecla não chama a atenção, mas ainda reenvia
        if (_result is not null) Put(_result(), _resultIcon, _resultBrush);
        else if (Link.Blocked is { } why) Put(L.T(why), "Warn", Link.Known ? "Warn" : "Dim");
        else if (!_ready) Put(L.T(Rest), "Open", "Dim");
        else if (_dirty) Put(L.T(Waiting), "Record", "Text");
        else Put(L.T(Rest), "Check", "Dim");
    }

    void Put(string text, string icon, string brush)
    {
        Status.Text = text; Status.Foreground = Ui.Brush(brush == "Good" ? "Text" : brush);
        Mark.Data = Ui.Icon(icon); Mark.Stroke = Ui.Brush(brush); Mark.Fill = icon == "Record" ? Ui.Brush("Bone") : null;
    }

    static Func<string> Stamp(string done) { var at = DateTime.Now.ToString("HH:mm"); return () => L.F("{0} às {1}", L.T(done), at); }

    async void Clicked(object s, RoutedEventArgs e) => await Run();

    /// <summary>Envia, se der. Também é o que Ctrl+Enter chama.</summary>
    public Task<bool> Run() => Run(Work, Done);

    public async Task<bool> Run(Func<Task>? work, string done)
    {
        if (work is null || !Go.IsEnabled) return false;
        Sending = true;
        Go.IsEnabled = false; Go.Visibility = Visibility.Hidden; Busy.Visibility = Visibility.Visible; Progress = 0;
        Put(L.T("Não desconecte o cabo"), "Cable", "Text");
        Device.Unconfirmed = 0;
        bool ok = false;
        try
        {
            await work();
            ok = true;
            if (Device.Unconfirmed == 0) { (_result, _resultIcon, _resultBrush) = (Stamp(done), "Check", "Good"); _dirty = false; }
            else (_result, _resultIcon, _resultBrush) = (() => L.T("Enviado, mas o teclado não confirmou tudo. Veja se mudou; se não, envie de novo."), "Warn", "Warn");
        }
        catch (Exception e) when (e is KeyboardException or IOException or UnauthorizedAccessException) { (_result, _resultIcon, _resultBrush) = (() => L.Cap(e.Message), "Warn", "Danger"); }
        finally { Sending = false; Busy.Visibility = Visibility.Collapsed; Go.Visibility = Visibility.Visible; Show(); Ui.Enter(Status, 4); }
        return ok;
    }
}

/// <summary>Página com uma ação principal, para o Ctrl+Enter da janela.</summary>
interface IPage { SendBar Bar { get; } }
