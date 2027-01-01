using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using SK80.App.Controls;
using SK80.Core;

namespace SK80.App.Pages;

public partial class ScreenPage : UserControl, IPage
{
    readonly DispatcherTimer _play = new();
    readonly WriteableBitmap _bitmap = new(Packets.ScreenWidth, Packets.ScreenHeight, 96, 96, PixelFormats.Bgra32, null);
    IReadOnlyList<SourceFrame> _frames = [];
    Framing _f = new(FitMode.Recortar, 1, 0.5, 0.5, System.Windows.Media.Colors.Black, 1, 0, 0);
    List<(int source, int delayMs)> _plan = [];
    int _at;
    bool _loading, _updating, _paused;
    readonly bool _ready;
    Func<string> _title = () => L.T("Telinha");

    public SendBar Bar => SendKey;

    public ScreenPage()
    {
        InitializeComponent();
        Phrase.Text = L.T("Olá!");
        L.Changed += Texts;
        _ready = true;
        Preview.Interactive = false;
        Preview.Light = k => LightSim.At(new(Store.Current.Lighting.Effect == Core.Effect.PorTecla ? Core.Effect.PorTecla : Core.Effect.Fixo, Store.Current.Lighting.Color, false, Store.Current.Lighting.Brightness, 0, Store.Current.Colors), 0, 0, k.Index, 0);
        Ink.Color = Color.FromRgb(0xEA, 0xE5, 0xD9); Paper.Color = Back.Color = System.Windows.Media.Colors.Black;
        Ink.ColorChanged += () => TextEdited(this, new()); Paper.ColorChanged += () => TextEdited(this, new());
        Back.ColorChanged += () => Change(_f with { Background = Back.Color });
        _play.Tick += (_, _) => Step();
        Crop.Changed += Change;
        Strip.TrimChanged += (a, b) => { _f = _f with { First = a, Last = b }; Replan(); };
        Strip.Scrubbed += i => { Pause(true); _at = Math.Max(0, _plan.FindIndex(p => _f.First + p.source >= i)); Draw(); };
        Loaded += (_, _) => { if (_plan.Count > 1 && !_paused) _play.Start(); Preview.InvalidateVisual(); };
        Unloaded += (_, _) => _play.Stop();
        SendKey.Ready = false;
        SendKey.Work = Send;
    }

    /// <summary>Muda o enquadramento e deixa claro que a telinha ainda não tem isto.</summary>
    void Change(Framing f)
    {
        _f = f;
        _updating = true; Zoom.Value = f.Zoom; _updating = false;
        SendKey.Dirty = true;
        Draw();
    }

    void OnDragOver(object s, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        Corners.Stroke = Ui.Brush("Bone");
        e.Handled = true;
    }
    void OnDragLeave(object s, DragEventArgs e) => Corners.Stroke = Ui.Brush("BoneEdge");

    async void OnDrop(object s, DragEventArgs e)
    {
        OnDragLeave(s, e);
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) await LoadFiles(files);
    }

    void EmptyClick(object s, System.Windows.Input.MouseButtonEventArgs e) => Open(s, e);

    async void Open(object s, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = L.T("GIFs e imagens") + "|*.gif;*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.tif;*.tiff|" + L.T("Todos os arquivos") + "|*.*", Multiselect = true };
        if (d.ShowDialog() == true) await LoadFiles(d.FileNames);
    }

    public async Task LoadFiles(string[] files)
    {
        if (_loading || SendBar.Sending) return;
        _loading = true;
        Busy.Visibility = Visibility.Visible;
        try
        {
            var frames = await Animation.Background(() =>
            {
                var all = new List<SourceFrame>();
                foreach (var f in files) all.AddRange(Animation.Load(f));
                // Imagens paradas numa sequência ficam 3 segundos cada.
                return files.Length > 1 ? all.Select(x => x.DelayMs == 500 ? x with { DelayMs = 3000 } : x).ToList() : all;
            });
            TextPanel.Visibility = Visibility.Collapsed;
            _title = files.Length == 1 ? () => Path.GetFileName(files[0]) : () => L.F("{0} imagens", files.Length);
            SetFrames(frames);
        }
        catch (KeyboardException x) { MainWindow.Say(L.Cap(x.Message), error: true); }
        finally { _loading = false; Busy.Visibility = Visibility.Collapsed; }
    }

    void SetFrames(IReadOnlyList<SourceFrame> frames)
    {
        _frames = frames;
        _f = _f with { Zoom = 1, CenterX = 0.5, CenterY = 0.5, First = 0, Last = frames.Count - 1 };
        _updating = true;
        Zoom.Value = 1;
        _updating = false;
        bool animated = frames.Count > 1;
        ShowBack();
        TrimRow.Visibility = SpeedRow.Visibility = Ui.Show(animated);
        Empty.Visibility = Visibility.Collapsed;
        Editor.Visibility = Visibility.Visible;
        SendKey.Ready = true;
        KeyboardView.Screen = _bitmap;
        Preview.InvalidateVisual();
        Pause(false);
        Replan();
    }

    void Replan()
    {
        if (_frames.Count == 0) return;
        _plan = Animation.Plan(Animation.Trim(_frames, _f), _f.Speed);
        _at = 0;
        Texts();
        SendKey.Dirty = true;
        Draw();
        _play.Stop();
        if (_plan.Count > 1 && !_paused) { _play.Interval = TimeSpan.FromMilliseconds(_plan[0].delayMs); _play.Start(); }
    }

    /// <summary>Os textos montados aqui, refeitos também quando o idioma muda.</summary>
    void Texts()
    {
        Title.Text = _title();
        PlayButton.ToolTip = L.T(_paused ? "Tocar" : "Pausar");
        if (_plan.Count == 0) return;
        Info.Text = _plan.Count == 1 ? L.T("Imagem parada, 160×96") : L.F("{0} de {1} quadros, {2} s por volta", _plan.Count, Packets.MaxFrames, (_plan.Sum(p => p.delayMs) / 1000.0).ToString("0.0"));
        TrimText.Text = _f.First == 0 && _f.Last == _frames.Count - 1 ? L.F("Todos os {0} quadros", _frames.Count) : L.F("Do quadro {0} ao {1}, de {2}", _f.First + 1, _f.Last + 1, _frames.Count);
    }

    void PlayPause(object s, RoutedEventArgs e) => Pause(!_paused);
    void Pause(bool pause)
    {
        _paused = pause;
        Ui.SetIcon(PlayButton, Ui.Icon(pause ? "Play" : "Pause"));
        PlayButton.ToolTip = L.T(pause ? "Tocar" : "Pausar");
        if (pause) _play.Stop(); else if (_plan.Count > 1) _play.Start();
    }

    void Step()
    {
        if (_plan.Count < 2) { _play.Stop(); return; }
        _at = (_at + 1) % _plan.Count;
        _play.Interval = TimeSpan.FromMilliseconds(_plan[_at].delayMs);
        Draw();
    }

    void Draw()
    {
        if (_plan.Count == 0) return;
        var frame = _frames[_f.First + _plan[_at].source];
        Crop.Show(frame.Image, _f);
        ZoomText.Text = $"{_f.Zoom:0.0}×";
        if (_frames.Count > 1) Strip.Show(_frames, _f.First, _f.Last, _f.First + _plan[_at].source);
        var px = Animation.Render(frame, _f);
        for (int i = 0; i < px.Length; i += 4) // mesma perda de cor do RGB565 da tela
        {
            px[i] = (byte)(px[i] >> 3 << 3 | px[i] >> 5); px[i + 1] = (byte)(px[i + 1] >> 2 << 2 | px[i + 1] >> 6); px[i + 2] = (byte)(px[i + 2] >> 3 << 3 | px[i + 2] >> 5);
        }
        _bitmap.WritePixels(new(0, 0, Packets.ScreenWidth, Packets.ScreenHeight), px, Packets.ScreenWidth * 4, 0);
    }

    void ModeChanged(object s, RoutedEventArgs e)
    {
        var mode = (FitMode)int.Parse((string)((RadioButton)s).Tag);
        Change(_f with { Mode = mode, Zoom = 1 });
        ShowBack();
    }

    // Texto já nasce no formato da telinha, então não tem bordas.
    void ShowBack() => BackRow.Visibility = Ui.Show(_f.Mode == FitMode.Inteira && TextPanel.Visibility != Visibility.Visible);

    void ZoomChanged(object s, RoutedPropertyChangedEventArgs<double> e) { if (_ready && !_updating) Change(_f with { Zoom = Zoom.Value }); }
    void Center(object s, RoutedEventArgs e) => Change(_f with { CenterX = 0.5, CenterY = 0.5 });

    void SpeedChanged(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready) return;
        SpeedText.Text = $"{Speed.Value:0.##}×";
        _f = _f with { Speed = Speed.Value };
        Replan();
    }

    void ShowText(object s, RoutedEventArgs e) { TextPanel.Visibility = Visibility.Visible; TextEdited(s, e); Phrase.Focus(); Phrase.SelectAll(); }

    void TextEdited(object s, RoutedEventArgs e)
    {
        if (!_ready || TextPanel.Visibility != Visibility.Visible || SendBar.Sending) return;
        SizeText.Text = $"{Size.Value:0}";
        if (string.IsNullOrWhiteSpace(Phrase.Text)) return;
        _title = () => L.T("Texto");
        SetFrames(Animation.Text(Phrase.Text, Ink.Color, Paper.Color, Size.Value, Scroll.IsChecked == true));
    }

    async Task Send()
    {
        var frames = _frames; var f = _f;
        var progress = new Progress<double>(v => SendKey.Progress = v);
        var data = await Animation.Background(() => Animation.Encode(frames, f));
        await Device.Run(k => k.UploadScreen(data, progress: progress));
    }
}
