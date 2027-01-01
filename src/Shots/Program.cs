using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SK80.App;
using SK80.App.Pages;
using SK80.Core;

// Confere o preparo das animações e fotografa as páginas. Não abre o teclado nem usa a configuração do usuário.
// Uso: Shots <pasta com amostras> <pasta de saída> [largura x altura] [idioma]
static class Program
{
    static int failed;
    static void Check(string name, bool ok) { Console.WriteLine((ok ? "ok      " : "FALHOU  ") + name); if (!ok) failed++; }

    [STAThread]
    static int Main(string[] args)
    {
        string samples = args[0], outDir = args[1];
        Directory.CreateDirectory(outDir);
        Store.Dir = Path.Combine(outDir, "config");
        if (Directory.Exists(Store.Dir)) Directory.Delete(Store.Dir, true);
        AnimationChecks(samples);

        var app = new SK80.App.App();
        app.InitializeComponent();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        string lang = args.Length > 3 ? args[3] : "pt";
        Store.Current.Language = lang; // o próprio programa aplica ao iniciar
        L.Use(lang);
        System.Globalization.CultureInfo.CurrentCulture = L.Culture; // como num Windows nesse idioma
        Store.Current.Normal[55] = KeyAction.Key(0xE0);
        Store.Current.Normal[13] = KeyAction.Media(0xE9);
        Store.Current.Normal[116] = KeyAction.Macro(0, MacroMode.UmaVez, 1);
        Store.Current.Normal[39] = KeyAction.Key(0x1A, Mods.LCtrl);
        Store.Current.KeysPending = true;
        Store.Current.Macros.Add(new() { Name = lang == "pt" ? "Assinatura" : "Signature", Events = [new(MacroEventKind.KeyDown, 4, 80), new(MacroEventKind.KeyUp, 4, 120), new(MacroEventKind.KeyDown, 5, 75), new(MacroEventKind.KeyUp, 5, 0)] });
        LanguageChecks();
        var w = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
        app.MainWindow = w;
        w.Show();
        w.Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                // args[2], opcional: largura x altura da janela
                if (args.Length > 2) { var d = args[2].Split('x'); w.Width = int.Parse(d[0]); w.Height = int.Parse(d[1]); }
                void Snap(string name) { Fits(w, name); Shot(w, Path.Combine(outDir, name + ".png")); }
                w.Show(0); await Settle(); Snap("telinha-vazia");
                var page = (ScreenPage)w.Host.Content;
                await page.LoadFiles([Path.Combine(samples, "amostra.gif")]);
                page.Zoom.Value = 1.8; await Settle(); Snap("telinha-gif");
                DragChecks(page.Crop);
                StripChecks(page);
                Click(page, "Imagem inteira"); await Settle();
                Check("inteira começa mostrando tudo", page.Zoom.Value == 1);
                page.Zoom.Value = 1.3; await Settle(); Snap("telinha-inteira");
                Check("aproximar funciona na imagem inteira", page.ZoomText.Text.StartsWith("1,3") || page.ZoomText.Text.StartsWith("1.3"));
                page.Back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Settle(); SnapPopup(Path.Combine(outDir, "popup-cor.png"));
                Click(page, "Criar texto"); await Settle(); Snap("telinha-texto");
                await page.LoadFiles([Path.Combine(samples, "foto.jpg"), Path.Combine(samples, "quadrantes.png")]); await Settle();
                Check("duas imagens viram apresentação de 6 s", page.Info.Text.Contains("6,0") || page.Info.Text.Contains("6.0"));
                await page.LoadFiles([Path.Combine(samples, "foto.jpg")]); Click(page, "Recortar"); await Settle(); Snap("telinha-foto");
                if (Link.Blocked is null)
                {
                    // Envio de mentira: nada vai para o teclado.
                    var gate = new TaskCompletionSource();
                    var run = page.Bar.Run(async () => { page.Bar.Progress = 0.62; await gate.Task; }, "Na telinha");
                    await Settle(); Snap("telinha-enviando"); gate.SetResult();
                    Check("envio termina e avisa", await run && page.Bar.Status.Text.Contains(L.T("Na telinha")) && !page.Bar.Dirty);
                    await Settle(); Snap("telinha-enviada");
                }
                w.Show(1); await Settle(); Snap("luz-fixa");
                var luz = (LightPage)w.Host.Content;
                luz.Effects.SelectedIndex = 7; luz.Random.IsChecked = true; luz.Speed.Value = 4; await Settle(); Snap("luz-efeito");
                luz.Effects.SelectedIndex = 0; await Settle(); Click(luz, "Arco-íris"); luz.Wasd(luz, new()); await Settle(); Snap("luz-por-tecla");
                w.Show(2); await Settle(); Snap("teclas-vazia");
                var k = (KeysPage)w.Host.Content;
                k.Board.Selected.Add(55); k.LayerRefresh(); await Settle(); Snap("teclas");
                k.Board.Selected.Clear(); k.Board.Selected.Add(116); k.LayerRefresh(); await Settle(); Snap("teclas-macro");
                k.Mode.IsDropDownOpen = true; await Settle(); SnapPopup(Path.Combine(outDir, "popup-lista.png")); k.Mode.IsDropDownOpen = false;
                w.Show(3); await Settle(); var m = (MacrosPage)w.Host.Content; m.Steps.SelectedIndex = 1; await Settle(); Snap("macros");
                Click(m, "Capturar"); await Settle(); Snap("macros-capturando"); Click(m, "Parar"); Check("captura vazia não apaga os passos", m.Steps.Items.Count == 4);
                w.Show(4); await Settle(); Snap("ajustes");
                foreach (var t in new[] { "SK80 não encontrado", "Programa da Womier aberto", "Procurando o teclado" }) { w.Status.Text = L.T(t); await Settle(); Fits(w, "topo"); if (t[0] == 'P') Shot(w, Path.Combine(outDir, "topo.png")); }
                MainWindow.Say(L.T("Cores copiadas do teclado.")); await Settle(); Snap("aviso");
                _ = MainWindow.Ask(L.T("Voltar todas as teclas ao de fábrica?"), L.T("As trocas das duas camadas, normal e com Fn, são apagadas daqui. Para o teclado também voltar, grave em seguida."), L.T("Voltar tudo")); await Settle(); Snap("pergunta");
                Check("fotografado em " + lang, L.Code == lang);
                if (L.Code == "pt") await SwitchChecks(w);
                Check("nenhum texto sem tradução" + string.Concat(L.Missing.Select(x => "\n          " + x)), L.Missing.Count == 0);
            }
            catch (Exception e) { Console.WriteLine(e); failed++; }
            app.Shutdown();
        });
        app.Run();
        Console.WriteLine(failed == 0 ? "tudo certo" : $"{failed} falhas");
        return failed;
    }

    /// <summary>Todos os idiomas têm os mesmos textos e as mesmas lacunas.</summary>
    static void LanguageChecks()
    {
        static string Gaps(string t) => string.Concat(System.Text.RegularExpressions.Regex.Matches(t, @"\{\d\}").Select(m => m.Value).Order());
        var en = L.Load("en");
        foreach (var (code, _) in L.All.Skip(1))
        {
            var m = L.Load(code);
            Check($"idioma {code} completo", m.Keys.ToHashSet().SetEquals(en.Keys) && m.All(x => x.Value.Length > 0 && Gaps(x.Key) == Gaps(x.Value)));
        }
    }

    /// <summary>Troca o idioma com tudo aberto e procura texto que ficou no idioma anterior.</summary>
    static async Task SwitchChecks(MainWindow w)
    {
        foreach (var (code, _) in L.All.Skip(1).Append(L.All[0]))
        {
            L.Use(code);
            var old = code == "pt" ? [] : L.Load(code).Where(x => x.Key != x.Value && x.Key.Length > 3).Select(x => x.Key).Except(L.Load(code).Values).ToHashSet();
            var stuck = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                w.Show(i); await Task.Delay(60); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                stuck.AddRange(Texts((FrameworkElement)w.Host.Content).Concat(Texts((FrameworkElement)w.Nav)).Where(t => old.Contains(t.Text)).Select(t => t.Text));
            }
            Check($"troca para {code} com tudo aberto" + string.Concat(stuck.Distinct().Select(x => "\n          ficou: " + x)), stuck.Count == 0);
        }
        Check("volta ao português", ((RadioButton)w.Nav.Children[0]).Content as string == "Telinha");
    }

    static IEnumerable<TextBlock> Texts(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is UIElement { IsVisible: false }) continue;
            if (c is TextBlock t) yield return t; else foreach (var x in Texts(c)) yield return x;
        }
    }

    static readonly HashSet<string> Seen = [];
    /// <summary>Acusa texto cortado, encolhido com reticências ou que invade o vizinho.</summary>
    static void Fits(Window w, string where)
    {
        foreach (var t in Texts((DependencyObject)w.Content))
        {
            if (t.Text.Length == 0 || t.ActualWidth == 0) continue;
            var free = new TextBlock { Text = t.Text, FontFamily = t.FontFamily, FontSize = t.FontSize, FontWeight = t.FontWeight, UseLayoutRounding = true, Language = t.Language };
            TextOptions.SetTextFormattingMode(free, TextFormattingMode.Display);
            free.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            bool cut = t.TextWrapping == TextWrapping.NoWrap && t.Inlines.Count < 2 && free.DesiredSize.Width > t.ActualWidth + 1.5;
            for (DependencyObject? p = t; !cut && p is FrameworkElement e && p is not ScrollContentPresenter; p = VisualTreeHelper.GetParent(p))
                cut = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(e) is { } clip && clip.Bounds.Width + 1.5 < Math.Min(e.ActualWidth, free.DesiredSize.Width);
            if (cut && Seen.Add(t.Text)) Console.WriteLine($"cortado  {where}: “{t.Text}” ({free.DesiredSize.Width:0} em {t.ActualWidth:0})");
        }
    }

    /// <summary>Arrasta a moldura como o mouse faria: meio, cantos e para fora da imagem.</summary>
    static void DragChecks(SK80.App.Controls.CropEditor crop)
    {
        static bool Same(double a, double b) => Math.Abs(a - b) < 0.01;
        var r = crop.CropRect; var mid = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
        crop.Grab(mid); crop.DragTo(mid + new Vector(20, -15));
        var m = crop.CropRect;
        Check("arrastar move sem mudar o tamanho", Same(m.X, r.X + 20) && Same(m.Y, r.Y - 15) && Same(m.Width, r.Width));
        for (int n = 0; n < 4; n++)
        {
            var a = crop.CropRect; Point[] k = [a.TopLeft, a.TopRight, a.BottomRight, a.BottomLeft];
            crop.Grab(k[n]); crop.DragTo(k[n] + (k[(n + 2) % 4] - k[n]) * 0.1);
            var b = crop.CropRect; Point[] q = [b.TopLeft, b.TopRight, b.BottomRight, b.BottomLeft];
            Check($"canto {n + 1} encolhe com o oposto parado", (q[(n + 2) % 4] - k[(n + 2) % 4]).Length < 0.01 && Same(b.Width, a.Width * 0.9) && Same(b.Width / b.Height, 160 / 96.0));
        }
        r = crop.CropRect; mid = new(r.X + r.Width / 2, r.Y + r.Height / 2);
        crop.Grab(mid); crop.DragTo(new(-9999, 9999)); m = crop.CropRect;
        crop.Grab(new(m.X + m.Width / 2, m.Y + m.Height / 2)); crop.DragTo(new(m.X + m.Width / 2 + 10, m.Y + m.Height / 2));
        Check("para na borda e volta sem folga", Same(m.Width, r.Width) && Same(crop.CropRect.X, m.X + 10));
    }

    /// <summary>Fotografa o que abriu por cima da janela, que mora em outra janela do Windows.</summary>
    static void SnapPopup(string path)
    {
        var root = PresentationSource.CurrentSources.Cast<PresentationSource>().Select(s => s.RootVisual).OfType<FrameworkElement>().LastOrDefault(v => v is not Window && v.ActualWidth > 0);
        Check("abre por cima: " + Path.GetFileName(path), root is not null);
        if (root is null) return;
        var bmp = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(root);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(path); png.Save(f);
    }

    static void StripChecks(ScreenPage page)
    {
        var strip = page.Strip; double w = strip.ActualWidth;
        strip.Press(5); strip.Pull(w * 0.25); strip.Press(w - 5); strip.Pull(w * 0.75);
        Check("linha do tempo corta as pontas", page.TrimText.Text == L.F("Do quadro {0} ao {1}, de {2}", 7, 18, 24));
        strip.Press(w / 2);
        Check("clicar na linha do tempo pausa", (string)page.PlayButton.ToolTip == L.T("Tocar"));
    }

    static async Task Settle() { await Task.Delay(220); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); }

    static void Click(DependencyObject root, string content)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is RadioButton r && r.Content as string == L.T(content)) { r.IsChecked = true; r.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
            else if (c is Button b && b.Content as string == L.T(content)) b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            else Click(c, content);
        }
    }

    static void Shot(Window w, string path)
    {
        var root = (FrameworkElement)w.Content;
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            dc.DrawRectangle(w.Background, null, new(0, 0, root.ActualWidth, root.ActualHeight));
            dc.DrawRectangle(new VisualBrush(root), null, new(0, 0, root.ActualWidth, root.ActualHeight));
        }
        var r = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        r.Render(v);
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r));
        using var s = File.Create(path); e.Save(s);
    }

    static void AnimationChecks(string samples)
    {
        static (byte r, byte g, byte b) At(byte[] px, int x, int y) { int o = (y * 160 + x) * 4; return (px[o + 2], px[o + 1], px[o]); }
        static bool Near((byte r, byte g, byte b) c, int r, int g, int b) => Math.Abs(c.r - r) + Math.Abs(c.g - g) + Math.Abs(c.b - b) < 40;
        var full = new Framing(FitMode.Recortar, 1, 0.5, 0.5, Colors.Lime, 1, 0, 0);

        // disposal.gif: 320×192. Quadro 1 vermelho; quadro 2 quadrado azul que se apaga; quadro 3 quadrado verde parcial.
        var g = Animation.Load(Path.Combine(samples, "disposal.gif"));
        Check("GIF: 3 quadros com os tempos certos", g.Count == 3 && g[0].DelayMs == 100 && g[1].DelayMs == 250 && g[2].DelayMs == 700);
        var b1 = Animation.Render(g[1], full); var b2 = Animation.Render(g[2], full);
        Check("GIF: quadro parcial compõe sobre o anterior", Near(At(b1, 10, 10), 0, 0, 255) && Near(At(b1, 150, 90), 255, 0, 0));
        Check("GIF: terceiro quadro no lugar certo", Near(At(b2, 150, 10), 0, 255, 0) && Near(At(b2, 150, 90), 255, 0, 0));

        // quadrantes.png: 400×400, vermelho | verde / azul | branco
        var q = Animation.Load(Path.Combine(samples, "quadrantes.png"))[0];
        var px = Animation.Render(q, full);
        Check("recorte preenche a tela inteira", Near(At(px, 0, 0), 255, 0, 0) && Near(At(px, 159, 0), 0, 255, 0) && Near(At(px, 0, 95), 0, 0, 255) && Near(At(px, 159, 95), 255, 255, 255));
        px = Animation.Render(q, full with { Zoom = 4, CenterX = 1, CenterY = 1 });
        Check("recorte no canto fica só com o canto", Near(At(px, 0, 0), 255, 255, 255) && Near(At(px, 159, 95), 255, 255, 255));
        px = Animation.Render(q, full with { Mode = FitMode.Inteira });
        Check("imagem inteira usa a cor das bordas", Near(At(px, 5, 50), 0, 255, 0) && Near(At(px, 40, 10), 255, 0, 0) && Near(At(px, 120, 90), 255, 255, 255));
        bool inside = true;
        foreach (var (w, h) in new[] { (400, 400), (1000, 50), (50, 1000), (160, 96), (3, 3) })
            foreach (var z in new[] { 0.1, 1, 3.3, 99 }) foreach (var c in new[] { -5.0, 0, 0.5, 1, 5 })
            {
                var r = full with { Zoom = z, CenterX = c, CenterY = c }; var k = r.Crop(w, h);
                inside &= k.X >= -1e-6 && k.Y >= -1e-6 && k.Right <= w + 1e-6 && k.Bottom <= h + 1e-6 && Math.Abs(k.Width / k.Height - 160 / 96.0) < 1e-6;
            }
        Check("recorte nunca sai da imagem nem da proporção", inside);
        // Inteira aproximada: a barra lateral some quando a moldura cabe na imagem.
        px = Animation.Render(q, full with { Mode = FitMode.Inteira, Zoom = 1.3 });
        Check("inteira aproximada diminui as bordas", Near(At(px, 5, 50), 0, 255, 0) && Near(At(px, 24, 10), 255, 0, 0));
        px = Animation.Render(q, full with { Mode = FitMode.Inteira, Zoom = 2 });
        Check("inteira bem aproximada enche a tela", Near(At(px, 0, 0), 255, 0, 0) && Near(At(px, 159, 95), 255, 255, 255));
        px = Animation.Render(q, full with { Mode = FitMode.Esticar });
        Check("esticar enche a tela", Near(At(px, 2, 2), 255, 0, 0) && Near(At(px, 157, 93), 255, 255, 255));
        px = Animation.Render(q, full with { Mode = FitMode.Esticar, Zoom = 3, CenterX = 0, CenterY = 0 });
        Check("esticar aproximado mostra só o canto", Near(At(px, 157, 93), 255, 0, 0));

        SourceFrame F(int ms) => new(q.Image, ms);
        var slow = Animation.Plan([F(3000), F(3000)], 1);
        Check("quadro longo é repetido", slow.Count == 12 && slow.Sum(p => p.delayMs) == 6000 && slow.All(p => p.delayMs <= 510));
        var many = Animation.Plan(Enumerable.Repeat(F(40), 600).ToList(), 1);
        Check("600 quadros viram 255 com a mesma duração", many.Count == 255 && Math.Abs(many.Sum(p => p.delayMs) - 24000) < 600 && many[^1].source > 590);
        Check("trecho escolhido", Animation.Trim(g, full with { First = 1, Last = 2 }).SequenceEqual(g.Skip(1)));
        var data = Animation.Encode(g, full with { First = 0, Last = 2 });
        Check("codifica: 3 tempos viram 4 quadros", data[0] == 4 && data[1] == 50 && data[2] == 125 && data[3] == 175 && data[4] == 175);
        Check("texto correndo cabe na tela", Animation.Encode(Animation.Text("Teste de texto bem comprido na telinha", Colors.White, Colors.Black, 36, true), full with { Last = 999 })[0] is > 19 and <= 255);
        bool refused = false; try { Animation.Load(Path.Combine(samples, "ruim.gif")); } catch (KeyboardException) { refused = true; }
        Check("arquivo estragado dá mensagem, não quebra", refused);
    }
}
