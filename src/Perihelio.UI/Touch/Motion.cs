using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace Perihelio.UI.Touch;

/// <summary>Cómo se mueve un dibujo o un texto al cambiar lo que representa.</summary>
public enum Move
{
    None,

    /// <summary>Un latido.</summary>
    Beat,

    /// <summary>La línea se traza de nuevo.</summary>
    Draw,

    /// <summary>Se balancea hasta quedarse quieto.</summary>
    Swing,

    /// <summary>Aparece poco a poco.</summary>
    Fade,
}

/// <summary>
/// Los movimientos cortos de la interfaz, para ponerlos desde las vistas. Ninguno se repite: en cuanto
/// acaba no se vuelve a dibujar nada, que en el reloj cada fotograma cuesta.
/// </summary>
public static class Motion
{
    /// <summary>Desde dónde entra un control cuando se hace visible.</summary>
    public static readonly AttachedProperty<Vector> EnterProperty =
        AvaloniaProperty.RegisterAttached<Control, Vector>("Enter", typeof(Motion));

    public static readonly AttachedProperty<Move> MoveProperty =
        AvaloniaProperty.RegisterAttached<Control, Move>("Move", typeof(Motion));

    /// <summary>Lo que representa: al cambiar, el control hace su movimiento.</summary>
    public static readonly AttachedProperty<object?> StateProperty =
        AvaloniaProperty.RegisterAttached<Control, object?>("State", typeof(Motion));

    private static readonly AttachedProperty<Glide?> GlideProperty =
        AvaloniaProperty.RegisterAttached<Control, Glide?>("Glide", typeof(Motion));

    /// <summary>El centro de los iconos, que van sobre 32×32.</summary>
    private static readonly Vector IconCenter = new(16, 16);

    static Motion()
    {
        Visual.IsVisibleProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            if (change.GetNewValue<bool>() && GetEnter(control) is var from && from != default)
            {
                Enter(control, from);
            }
        });
        StateProperty.Changed.AddClassHandler<Control>((control, _) =>
        {
            // Al abrir una página todo «cambia» por primera vez, y eso no es un cambio.
            if (control.IsLoaded)
            {
                Play(control, GetMove(control));
            }
        });
    }

    public static Vector GetEnter(Control control) => control.GetValue(EnterProperty);

    public static void SetEnter(Control control, Vector value) => control.SetValue(EnterProperty, value);

    public static Move GetMove(Control control) => control.GetValue(MoveProperty);

    public static void SetMove(Control control, Move value) => control.SetValue(MoveProperty, value);

    public static object? GetState(Control control) => control.GetValue(StateProperty);

    public static void SetState(Control control, object? value) => control.SetValue(StateProperty, value);

    /// <summary>Entra desde un poco más allá mientras aparece.</summary>
    public static void Enter(Control control, Vector from) => Run(control, 220, done =>
    {
        control.RenderTransform = new TranslateTransform(from.X * (1 - done), from.Y * (1 - done));
        control.Opacity = done;
    });

    private static void Play(Control control, Move move)
    {
        switch (move)
        {
            case Move.Beat:
                Run(control, 420, Around(control, done => Matrix.CreateScale(Beat(done), Beat(done))));
                break;
            case Move.Swing:
                Run(control, 600, Around(control, done => Matrix.CreateRotation(-0.6 * Math.Cos(done * Math.PI * 1.5) * (1 - done))));
                break;
            case Move.Draw when control is Shape shape:
                // Un trazo y un hueco tan largos como la línea entera: al correrlos, la línea se dibuja.
                const double Length = 24;
                shape.StrokeDashArray = [Length, Length];
                Run(control, 500, done => shape.StrokeDashOffset = Length * (1 - done), () =>
                {
                    shape.ClearValue(Shape.StrokeDashArrayProperty);
                    shape.ClearValue(Shape.StrokeDashOffsetProperty);
                });
                break;
            case Move.Fade:
                Run(control, 260, done => control.Opacity = done);
                break;
        }

        static double Beat(double done) => 1 + (0.32 * Math.Sin(done * Math.PI));
    }

    /// <summary>Gira o agranda un icono por su centro, encima del tamaño que ya le da su estilo.</summary>
    private static Action<double> Around(Control icon, Func<double, Matrix> change)
    {
        icon.ClearValue(Visual.RenderTransformProperty);
        var style = icon.RenderTransform?.Value ?? Matrix.Identity;
        var center = IconCenter - icon.RenderTransformOrigin.ToPixels(icon.Bounds.Size);
        return done => icon.RenderTransform = new MatrixTransform(
            Matrix.CreateTranslation(-center.X, -center.Y) * change(done) * Matrix.CreateTranslation(center.X, center.Y) * style);
    }

    /// <summary>Al terminar quita todo lo que ha puesto y manda otra vez el estilo.</summary>
    private static void Run(Control control, double milliseconds, Action<double> step, Action? end = null)
    {
        control.GetValue(GlideProperty)?.Finish();
        if (!Glide.IsEnabled || TopLevel.GetTopLevel(control) is null)
        {
            end?.Invoke();
            return;
        }

        var glide = new Glide(control, step);
        control.SetValue(GlideProperty, glide);
        glide.Jump(0);
        glide.To(1, milliseconds, () =>
        {
            control.ClearValue(GlideProperty);
            control.ClearValue(Visual.RenderTransformProperty);
            control.ClearValue(Visual.OpacityProperty);
            end?.Invoke();
        });
    }
}
