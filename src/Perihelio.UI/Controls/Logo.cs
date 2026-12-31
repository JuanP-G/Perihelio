using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Perihelio.UI.Controls;

/// <summary>
/// El logo: la Tierra en el perihelio, el punto de su órbita más cercano al Sol. Con <see cref="Progress"/> da la
/// vuelta completa y va dejando la órbita dibujada. Es el mismo dibujo que docs/logo.svg.
/// </summary>
public sealed class Logo : Control
{
    public static readonly StyledProperty<double> ProgressProperty = AvaloniaProperty.Register<Logo, double>(nameof(Progress), 1);

    public static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<Logo, IBrush?>(nameof(Ink));

    public static readonly StyledProperty<IBrush?> SunProperty = AvaloniaProperty.Register<Logo, IBrush?>(nameof(Sun));

    /// <summary>El dibujo está hecho sobre un cuadrado de este tamaño.</summary>
    private const double Side = 98;

    // La órbita, tumbada y centrada en el cero. El Sol está en su foco, como el de verdad.
    private const double Long = 41;
    private const double Short = 35.5;
    private const double SunDistance = 20.5;
    private const double Tilt = -40 * Math.PI / 180;

    /// <summary>Lo que se deja libre a cada lado de la Tierra, en radianes.</summary>
    private const double Gap = 0.35;

    static Logo() => AffectsRender<Logo>(ProgressProperty, InkProperty, SunProperty);

    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public IBrush? Ink
    {
        get => GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    public IBrush? Sun
    {
        get => GetValue(SunProperty);
        set => SetValue(SunProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        using var place = context.PushTransform(
            Matrix.CreateRotation(Tilt)
            * Matrix.CreateTranslation(Side / 2, Side / 2)
            * Matrix.CreateScale(Bounds.Width / Side, Bounds.Height / Side));

        var sun = 10 * Math.Clamp(Progress / 0.35, 0, 1);
        context.DrawEllipse(Sun, null, new Point(SunDistance, 0), sun, sun);

        var earth = Progress * 2 * Math.PI;
        if (earth > 2 * Gap)
        {
            context.DrawGeometry(null, new Pen(Ink, 5.5, lineCap: PenLineCap.Round), Orbit(Gap, earth - Gap));
        }

        context.DrawEllipse(Ink, null, At(earth), 6.5, 6.5);
    }

    private static StreamGeometry Orbit(double from, double to)
    {
        var orbit = new StreamGeometry();
        using var draw = orbit.Open();
        draw.BeginFigure(At(from), isFilled: false);
        draw.ArcTo(At(to), new Size(Long, Short), 0, to - from > Math.PI, SweepDirection.Clockwise);
        draw.EndFigure(isClosed: false);
        return orbit;
    }

    private static Point At(double angle) => new(Long * Math.Cos(angle), Short * Math.Sin(angle));
}
