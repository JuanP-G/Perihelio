using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Perihelio.Core.Weather;

namespace Perihelio.UI.Controls;

/// <summary>
/// El cielo que hace ahora, detrás de la hora. Está pensado para un procesador lento y sin tarjeta gráfica:
/// lo difuminado (degradado, sol, estrellas, nubes) se pinta una vez en una imagen, y en cada fotograma solo
/// se mueven imágenes o rayas. Cada tiempo usa los mínimos fotogramas con los que se ve bien, y el despejado
/// no usa ninguno.
/// </summary>
public sealed class SkyView : Control
{
    public static readonly StyledProperty<Scene?> SceneProperty =
        AvaloniaProperty.Register<SkyView, Scene?>(nameof(Scene));

    /// <summary>Segundos de animación. La posición de todo sale de aquí, así que una captura se puede repetir.</summary>
    public static readonly StyledProperty<double> SecondsProperty =
        AvaloniaProperty.Register<SkyView, double>(nameof(Seconds));

    /// <summary>Algo lo tapa: se queda quieto para no gastar en lo que no se ve.</summary>
    public static readonly StyledProperty<bool> IsCoveredProperty =
        AvaloniaProperty.Register<SkyView, bool>(nameof(IsCovered));

    private const double W = 800;
    private const double H = 480;

    /// <summary>Lo que mide la tira de luces antes de repetirse: dos pantallas.</summary>
    private const double LoopWidth = 1600;

    private static readonly Drop[] Drops = CreateDrops(80);
    private static readonly Flake[] Flakes = CreateFlakes(50);

    /// <summary>
    /// Las nubes del reloj original no tienen forma: son luces muy difuminadas que cruzan hacia la derecha,
    /// todas juntas y siempre a la misma velocidad (23 píxeles por segundo, medidos en un vídeo suyo).
    /// </summary>
    private static readonly Lights Clouds = new(23,
    [
        new(240, 30, 200, 220, 0.40),
        new(340, 270, 210, 190, 0.26),
        new(50, 430, 260, 200, 0.38),
        new(700, 390, 260, 190, 0.24),
        new(890, 110, 240, 230, 0.34),
        new(1130, 420, 260, 190, 0.36),
        new(1330, 80, 200, 200, 0.38),
        new(1430, 300, 220, 190, 0.24),
    ]);

    /// <summary>Bancos alargados y más lentos.</summary>
    private static readonly Lights FogBanks = new(10,
    [
        new(200, 90, 480, 90, 0.24),
        new(760, 230, 560, 100, 0.26),
        new(1300, 110, 460, 90, 0.22),
        new(300, 410, 560, 110, 0.28),
        new(1100, 400, 520, 100, 0.26),
    ]);

    private static readonly ImmutablePen[] RainPens =
    [
        new(new ImmutableSolidColorBrush(Colors.White, 0.22), 1.5),
        new(new ImmutableSolidColorBrush(Colors.White, 0.34), 2),
        new(new ImmutableSolidColorBrush(Colors.White, 0.48), 2.5),
    ];

    private static readonly ImmutableSolidColorBrush[] SnowBrushes =
    [
        new(Colors.White, 0.45),
        new(Colors.White, 0.65),
        new(Colors.White, 0.85),
    ];

    private readonly DispatcherTimer _timer;
    private RenderTargetBitmap? _background;
    private RenderTargetBitmap? _lights;

    static SkyView() => AffectsRender<SkyView>(SceneProperty, SecondsProperty);

    public SkyView()
    {
        // Por detrás de los toques: si el procesador va justo, se retrasa el cielo y no la respuesta al dedo.
        _timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher.UIThread);
        _timer.Tick += (_, _) => Seconds += _timer.Interval.TotalSeconds;
    }

    public Scene? Scene
    {
        get => GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    public double Seconds
    {
        get => GetValue(SecondsProperty);
        set => SetValue(SecondsProperty, value);
    }

    public bool IsCovered
    {
        get => GetValue(IsCoveredProperty);
        set => SetValue(IsCoveredProperty, value);
    }

    public bool IsMoving => _timer.IsEnabled;

    public static int FramesPerSecond(Sky? sky) => sky switch
    {
        Sky.Rain or Sky.Storm or Sky.Drizzle => 20,
        Sky.Snow => 15,
        Sky.PartlyCloudy or Sky.Cloudy or Sky.Fog => 10,
        _ => 0,
    };

    public override void Render(DrawingContext context)
    {
        if (Scene is not { } scene)
        {
            return;
        }

        _background ??= PaintBackground(scene);
        context.DrawImage(_background, new Rect(0, 0, W, H));

        switch (scene.Sky)
        {
            case Sky.PartlyCloudy or Sky.Cloudy:
                DrawLights(context, Clouds);
                break;
            case Sky.Fog:
                DrawLights(context, FogBanks);
                break;
            case Sky.Drizzle:
                DrawRain(context, Drops.Length / 3, speed: 0.6, length: 0.55);
                break;
            case Sky.Rain:
                DrawRain(context, Drops.Length * 3 / 4, speed: 1, length: 1);
                break;
            case Sky.Storm:
                DrawRain(context, Drops.Length, speed: 1.25, length: 1.3);
                break;
            case Sky.Snow:
                DrawSnow(context);
                break;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SceneProperty)
        {
            Forget();
            StartOrStop();
        }
        else if (change.Property == IsCoveredProperty)
        {
            StartOrStop();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        StartOrStop();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        Forget();
        base.OnDetachedFromVisualTree(e);
    }

    private static RenderTargetBitmap Paint(double width, double height, Action<DrawingContext> paint)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize((int)width, (int)height));
        using var context = bitmap.CreateDrawingContext();
        paint(context);
        return bitmap;
    }

    private static RenderTargetBitmap PaintBackground(Scene scene) => Paint(W, H, context =>
    {
        var sky = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.6, RelativeUnit.Relative),
            GradientStops = { new GradientStop(scene.Palette.Top, 0), new GradientStop(scene.Palette.Bottom, 1) },
        };
        context.FillRectangle(sky, new Rect(0, 0, W, H));

        if (scene.Sky == Sky.Clear && scene.IsDay)
        {
            Glow(context, new Point(640, 10), 420, 420, Color.Parse("#B9E6F2"), 0.24);
            Glow(context, new Point(640, 10), 170, 170, Colors.White, 0.08);
            Glow(context, new Point(395, 175), 120, 120, Colors.White, 0.05);
            Glow(context, new Point(250, 300), 70, 70, Colors.White, 0.05);
        }
        else if (scene.Sky is Sky.Clear or Sky.PartlyCloudy && !scene.IsDay)
        {
            Glow(context, new Point(640, 30), 300, 300, Color.Parse("#C7D6F5"), 0.16);
            var random = new Random(11);
            for (var i = 0; i < 60; i++)
            {
                var brush = new ImmutableSolidColorBrush(Colors.White, 0.2 + (random.NextDouble() * 0.6));
                var radius = 0.7 + (random.NextDouble() * 1.1);
                context.DrawEllipse(brush, null, new Point(random.NextDouble() * W, random.NextDouble() * H), radius, radius);
            }
        }
    });

    private static RenderTargetBitmap PaintLights(Lights lights, Scene scene) => Paint(LoopWidth, H, context =>
    {
        // Con claros, las luces son de cielo azul. Nublado o con niebla no queda azul por ningún lado.
        var color = Color.Parse(scene.Sky == Sky.PartlyCloudy
            ? scene.IsDay ? "#7CCBFA" : "#6F93CC"
            : scene.IsDay ? "#C3C6C8" : "#7C828C");
        foreach (var light in lights.Spots)
        {
            // Lo que se sale por un lado entra por el otro: así la tira se repite sin que se note el corte.
            foreach (var x in new[] { light.X - LoopWidth, light.X, light.X + LoopWidth })
            {
                Glow(context, new Point(x, light.Y), light.RadiusX, light.RadiusY, color, light.Opacity);
            }
        }
    });

    private static void Glow(
        DrawingContext context, Point center, double radiusX, double radiusY, Color color, double opacity)
    {
        var brush = new RadialGradientBrush
        {
            // Cae como una campana, sin borde visible.
            GradientStops =
            {
                new GradientStop(WithOpacity(color, opacity), 0),
                new GradientStop(WithOpacity(color, opacity * 0.82), 0.25),
                new GradientStop(WithOpacity(color, opacity * 0.42), 0.5),
                new GradientStop(WithOpacity(color, opacity * 0.12), 0.75),
                new GradientStop(WithOpacity(color, 0), 1),
            },
        };
        context.DrawEllipse(brush, null, center, radiusX, radiusY);
    }

    private static Color WithOpacity(Color color, double opacity) =>
        Color.FromArgb((byte)Math.Round(opacity * 255), color.R, color.G, color.B);

    private static Drop[] CreateDrops(int count)
    {
        var random = new Random(3);
        return [.. Enumerable.Range(0, count).Select(i =>
            new Drop(random.NextDouble() * (W + 80), random.NextDouble(), 520 + (random.NextDouble() * 140), i % 3))];
    }

    private static Flake[] CreateFlakes(int count)
    {
        var random = new Random(5);
        return [.. Enumerable.Range(0, count).Select(i =>
            new Flake(random.NextDouble() * W, random.NextDouble(), random.NextDouble() * Math.Tau, i % 3))];
    }

    private void StartOrStop()
    {
        var frames = FramesPerSecond(Scene?.Sky);
        if (frames == 0 || IsCovered || TopLevel.GetTopLevel(this) is null)
        {
            _timer.Stop();
            return;
        }

        _timer.Interval = TimeSpan.FromSeconds(1.0 / frames);
        _timer.Start();
    }

    private void Forget()
    {
        _background?.Dispose();
        _background = null;
        _lights?.Dispose();
        _lights = null;
    }

    private void DrawLights(DrawingContext context, Lights lights)
    {
        _lights ??= PaintLights(lights, Scene!);

        // En píxeles enteros: es copiar una imagen, sin recalcular nada.
        var shift = Math.Floor(Wrap(Seconds * lights.Speed, LoopWidth));
        for (var x = shift - LoopWidth; x < W; x += LoopWidth)
        {
            var left = Math.Max(x, 0);
            var width = Math.Min(x + LoopWidth, W) - left;
            if (width > 0)
            {
                context.DrawImage(_lights, new Rect(left - x, 0, width, H), new Rect(left, 0, width, H));
            }
        }
    }

    private void DrawRain(DrawingContext context, int count, double speed, double length)
    {
        for (var i = 0; i < count; i++)
        {
            var drop = Drops[i];

            // Las de delante son más gruesas, más largas y más rápidas: da profundidad.
            var fall = drop.Speed * (0.75 + (drop.Depth * 0.25)) * speed;
            var size = (14 + (drop.Depth * 6)) * length;
            var y = Wrap((drop.Start * (H + size)) + (Seconds * fall), H + size) - size;
            var x = drop.X - (y * 0.12);
            context.DrawLine(RainPens[drop.Depth], new Point(x, y), new Point(x - (size * 0.12), y + size));
        }
    }

    private void DrawSnow(DrawingContext context)
    {
        foreach (var flake in Flakes)
        {
            var radius = 1.8 + (flake.Depth * 1.1);
            var y = Wrap((flake.Start * (H + 20)) + (Seconds * (28 + (flake.Depth * 16))), H + 20) - 10;
            var x = flake.X + (Math.Sin((Seconds * 0.8) + flake.Sway) * (8 + (flake.Depth * 5)));
            context.DrawEllipse(SnowBrushes[flake.Depth], null, new Point(x, y), radius, radius);
        }
    }

    private static double Wrap(double value, double length) => value - (Math.Floor(value / length) * length);

    private readonly record struct Drop(double X, double Start, double Speed, int Depth);

    private readonly record struct Flake(double X, double Start, double Sway, int Depth);

    private readonly record struct Spot(double X, double Y, double RadiusX, double RadiusY, double Opacity);

    /// <param name="Speed">Píxeles por segundo.</param>
    private sealed record Lights(double Speed, Spot[] Spots);
}
