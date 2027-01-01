using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SK80.Core;

namespace SK80.App;

public sealed record SourceFrame(BitmapSource Image, int DelayMs);
public enum FitMode { Recortar, Inteira, Esticar }

/// <param name="Zoom">1 mostra o máximo que o modo permite; 4 mostra a quarta parte disso.</param>
/// <param name="CenterX">Centro do enquadramento, de 0 a 1 na largura da imagem.</param>
/// <param name="First">Primeiro quadro usado (a partir de 0).</param>
/// <param name="Last">Último quadro usado, inclusive.</param>
public sealed record Framing(FitMode Mode, double Zoom, double CenterX, double CenterY, Color Background, double Speed, int First, int Last)
{
    public const double MaxZoom = 8;

    /// <summary>Largura por altura da moldura, em pixels da imagem.</summary>
    public double Ratio(double imageW, double imageH) => Mode == FitMode.Esticar ? imageW / imageH : (double)Packets.ScreenWidth / Packets.ScreenHeight;

    /// <summary>A parte da imagem que aparece na tela, em pixels dela. Em "Inteira" pode passar das bordas, e o que sobra recebe a cor de fundo.</summary>
    public Rect Crop(double imageW, double imageH)
    {
        double ratio = Ratio(imageW, imageH);
        double full = Mode == FitMode.Inteira ? Math.Max(imageW, imageH * ratio) : Math.Min(imageW, imageH * ratio);
        double w = full / Math.Clamp(Zoom, 1, MaxZoom), h = w / ratio;
        return new(Place(CenterX, w, imageW), Place(CenterY, h, imageH), w, h);
    }

    static double Place(double center, double size, double image) =>
        size >= image ? (image - size) / 2 : Math.Clamp(center * image - size / 2, 0, image - size);
}

/// <summary>Abre imagens e GIFs e prepara os quadros de 160×96 da telinha.</summary>
static class Animation
{
    const int W = Packets.ScreenWidth, H = Packets.ScreenHeight;
    const double MaxSide = 640; // dá nitidez para aproximar sem ocupar memória demais

    public static List<SourceFrame> Load(string path)
    {
        try
        {
            using var s = File.OpenRead(path);
            var d = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            return d is GifBitmapDecoder gif && gif.Frames.Count > 1 ? LoadGif(gif) : [new(Shrink(d.Frames[0]), 500)];
        }
        catch (Exception e) when (e is NotSupportedException or FileFormatException or IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            throw new KeyboardException(L.F("Não consegui abrir “{0}”. Use GIF, PNG, JPG ou BMP.", Path.GetFileName(path)), e);
        }
    }

    static List<SourceFrame> LoadGif(GifBitmapDecoder gif)
    {
        int w = Meta(gif.Metadata, "/logscrdesc/Width", gif.Frames[0].PixelWidth), h = Meta(gif.Metadata, "/logscrdesc/Height", gif.Frames[0].PixelHeight);
        BitmapSource? previous = null;
        var result = new List<SourceFrame>();
        foreach (var f in gif.Frames)
        {
            var m = f.Metadata as BitmapMetadata;
            var at = new Rect(Meta(m, "/imgdesc/Left", 0), Meta(m, "/imgdesc/Top", 0), f.PixelWidth, f.PixelHeight);
            int delay = Meta(m, "/grctlext/Delay", 10) * 10, disposal = Meta(m, "/grctlext/Disposal", 0);
            var composed = Compose(w, h, previous, f, at);
            result.Add(new(Shrink(composed), delay < 20 ? 100 : delay)); // mesmo critério dos navegadores
            previous = disposal switch
            {
                2 => Erase(w, h, composed, at),
                3 => previous,
                _ => composed,
            };
        }
        return result;
    }

    static int Meta(ImageMetadata? m, string query, int fallback)
    {
        try { return m is BitmapMetadata b && b.GetQuery(query) is { } v ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : fallback; }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException) { return fallback; }
    }

    static BitmapSource Compose(int w, int h, BitmapSource? below, BitmapSource frame, Rect at) => Draw(w, h, dc =>
    {
        if (below is not null) dc.DrawImage(below, new(0, 0, w, h));
        dc.DrawImage(frame, at);
    });

    static BitmapSource Erase(int w, int h, BitmapSource image, Rect hole) => Draw(w, h, dc =>
    {
        dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new(0, 0, w, h)), new RectangleGeometry(hole)));
        dc.DrawImage(image, new(0, 0, w, h));
        dc.Pop();
    });

    static BitmapSource Shrink(BitmapSource b)
    {
        double k = Math.Min(1, MaxSide / Math.Max(b.PixelWidth, b.PixelHeight));
        int w = Math.Max(1, (int)(b.PixelWidth * k)), h = Math.Max(1, (int)(b.PixelHeight * k));
        return Draw(w, h, dc => dc.DrawImage(b, new(0, 0, w, h)));
    }

    static BitmapSource Draw(int w, int h, Action<DrawingContext> draw)
    {
        var v = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var dc = v.RenderOpen()) draw(dc);
        var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        r.Render(v);
        r.Freeze();
        return r;
    }

    public static byte[] Render(SourceFrame f, Framing o)
    {
        double iw = f.Image.PixelWidth, ih = f.Image.PixelHeight;
        var c = o.Crop(iw, ih);
        double kx = W / c.Width, ky = H / c.Height;
        var at = new Rect(-c.X * kx, -c.Y * ky, iw * kx, ih * ky);
        var b = Draw(W, H, dc =>
        {
            dc.DrawRectangle(new SolidColorBrush(o.Background), null, new(0, 0, W, H));
            dc.DrawImage(f.Image, at);
        });
        var px = new byte[W * H * 4];
        b.CopyPixels(px, W * 4, 0);
        return px;
    }

    /// <summary>Encaixa a animação no limite da tela: até 255 quadros, cada um com até 510 ms.</summary>
    public static List<(int source, int delayMs)> Plan(IReadOnlyList<SourceFrame> frames, double speed)
    {
        var delays = frames.Select(f => Math.Max(2, (int)Math.Round(f.DelayMs / speed))).ToList();
        if (frames.Count == 1) return [(0, 500)];
        int total = delays.Sum(d => (d + Packets.MaxDelayMs - 1) / Packets.MaxDelayMs);
        if (total <= Packets.MaxFrames)
        {
            var r = new List<(int, int)>();
            for (int i = 0; i < delays.Count; i++)
            {
                int parts = (delays[i] + Packets.MaxDelayMs - 1) / Packets.MaxDelayMs;
                for (int p = 0; p < parts; p++) r.Add((i, delays[i] / parts));
            }
            return r;
        }
        // Longa demais: amostra em intervalos iguais de tempo, sem mudar a duração quando possível.
        long duration = delays.Sum(d => (long)d);
        int step = (int)Math.Min(Packets.MaxDelayMs, Math.Max(2, duration / Packets.MaxFrames));
        var sampled = new List<(int, int)>();
        int src = 0; long end = delays[0];
        for (int i = 0; i < Packets.MaxFrames; i++)
        {
            long t = i * duration / Packets.MaxFrames;
            while (t >= end && src < delays.Count - 1) end += delays[++src];
            sampled.Add((src, step));
        }
        return sampled;
    }

    public static IReadOnlyList<SourceFrame> Trim(IReadOnlyList<SourceFrame> frames, Framing o) =>
        frames.Skip(o.First).Take(Math.Max(1, o.Last - o.First + 1)).ToList();

    public static byte[] Encode(IReadOnlyList<SourceFrame> all, Framing o)
    {
        var frames = Trim(all, o);
        var cache = new Dictionary<int, byte[]>();
        return Packets.Screen(Plan(frames, o.Speed).Select(p =>
        {
            if (!cache.TryGetValue(p.source, out var px)) cache[p.source] = px = Render(frames[p.source], o);
            return (px, p.delayMs);
        }).ToList());
    }

    public static List<SourceFrame> Text(string text, Color ink, Color paper, double size, bool scroll)
    {
        const int k = 2; // desenha no dobro do tamanho para suavizar
        var t = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Bahnschrift"), size * k, new SolidColorBrush(ink), 1);
        if (!scroll) { t.MaxTextWidth = W * k; t.TextAlignment = TextAlignment.Center; }
        BitmapSource Frame(double x) => Draw(W * k, H * k, dc =>
        {
            dc.DrawRectangle(new SolidColorBrush(paper), null, new(0, 0, W * k, H * k));
            dc.DrawText(t, new(x, (H * k - t.Height) / 2));
        });
        if (!scroll) return [new(Frame(0), 500)];
        double travel = W * k + t.Width;
        int n = (int)Math.Clamp(travel / (4 * k), 20, 200);
        return Enumerable.Range(0, n).Select(i => new SourceFrame(Frame(W * k - travel * i / n), 40)).ToList();
    }

    /// <summary>O desenho do WPF precisa de uma thread STA; assim a interface não trava.</summary>
    public static Task<T> Background<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var th = new Thread(() =>
        {
            try { done.SetResult(work()); }
            catch (Exception e) { done.SetException(e); }
            finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
        return done.Task;
    }
}
