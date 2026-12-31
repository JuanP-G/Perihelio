using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Perihelio.UI.Touch;

namespace Perihelio.UI.Controls;

/// <summary>
/// Una rueda de números para la hora de la alarma: se desliza arriba y abajo, sigue un poco al soltarla y se
/// para en un número. También se puede tocar el de arriba o el de abajo.
/// </summary>
public sealed class NumberWheel : Control, IOwnsDrag
{
    public static readonly StyledProperty<int> ValueProperty =
        AvaloniaProperty.Register<NumberWheel, int>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Cuántos números hay: del 0 a este menos uno.</summary>
    public static readonly StyledProperty<int> CountProperty =
        AvaloniaProperty.Register<NumberWheel, int>(nameof(Count), 60);

    public static readonly StyledProperty<IBrush?> InkProperty =
        AvaloniaProperty.Register<NumberWheel, IBrush?>(nameof(Ink));

    private const double Step = 84;
    private const double FontSize = 80;

    private readonly Glide _glide;
    private readonly Stopwatch _watch = Stopwatch.StartNew();
    private double _position;
    private double _grabbedAt;
    private double _grabbedPosition;
    private double _lastY;
    private double _velocity;
    private double _travelled;
    private TimeSpan _lastMove;
    private bool _isSettling;

    static NumberWheel()
    {
        AffectsRender<NumberWheel>(CountProperty, InkProperty);
        ClipToBoundsProperty.OverrideDefaultValue<NumberWheel>(true);
    }

    public NumberWheel() => _glide = new Glide(this, position =>
    {
        _position = position;
        InvalidateVisual();
    });

    public int Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public int Count
    {
        get => GetValue(CountProperty);
        set => SetValue(CountProperty, value);
    }

    public IBrush? Ink
    {
        get => GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    public bool Owns(Vector total) => true;

    public override void Render(DrawingContext context)
    {
        // Sin esto solo se podría arrastrar tocando justo la tinta de un número.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        var face = new Typeface(GetValue(TextElement.FontFamilyProperty));
        var nearest = (int)Math.Round(_position);
        for (var i = nearest - 2; i <= nearest + 2; i++)
        {
            var distance = i - _position;
            var opacity = Math.Clamp(1 - (Math.Abs(distance) * 0.78), 0, 1);
            if (opacity <= 0)
            {
                continue;
            }

            var text = new FormattedText(
                Wrap(i).ToString("00"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, FontSize, Ink);
            text.SetFontFeatures([FontFeature.Parse("tnum")]);
            using (context.PushOpacity(opacity))
            {
                context.DrawText(text, new Point(
                    (Bounds.Width - text.Width) / 2,
                    ((Bounds.Height - text.Height) / 2) + (distance * Step)));
            }
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty && !_isSettling && Wrap((int)Math.Round(_glide.Value)) != Value)
        {
            _glide.Jump(Value);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Pointer.Capture(this);
        e.Handled = true;
        _glide.Jump(_position);
        (_grabbedAt, _grabbedPosition) = (e.GetPosition(this).Y, _position);
        (_lastY, _velocity, _travelled, _lastMove) = (_grabbedAt, 0, 0, _watch.Elapsed);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!ReferenceEquals(e.Pointer.Captured, this))
        {
            return;
        }

        var y = e.GetPosition(this).Y;
        var seconds = (_watch.Elapsed - _lastMove).TotalSeconds;
        if (seconds > 0.001)
        {
            _velocity = (_velocity * 0.4) + ((y - _lastY) / seconds * 0.6);
            _lastMove = _watch.Elapsed;
        }

        _lastY = y;
        _travelled = Math.Max(_travelled, Math.Abs(y - _grabbedAt));
        _glide.Jump(_grabbedPosition - ((y - _grabbedAt) / Step));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!ReferenceEquals(e.Pointer.Captured, this))
        {
            return;
        }

        e.Pointer.Capture(null);
        if (_travelled < 10)
        {
            // Un toque: va al número que hay debajo del dedo.
            SettleOn(_grabbedPosition + Math.Round((_grabbedAt - (Bounds.Height / 2)) / Step), 180);
            return;
        }

        var push = _watch.Elapsed - _lastMove > TimeSpan.FromMilliseconds(90) ? 0 : _velocity;
        SettleOn(_position - (push * 0.22 / Step), 420);
    }

    private void SettleOn(double position, double milliseconds)
    {
        var target = Math.Round(position);
        _glide.To(target, milliseconds, () => _glide.Jump(Wrap((int)target)));

        // El valor cambia ya: si se guarda mientras la rueda aún gira, vale el número en el que va a parar.
        _isSettling = true;
        SetCurrentValue(ValueProperty, Wrap((int)target));
        _isSettling = false;
    }

    private int Wrap(int value) => ((value % Count) + Count) % Count;
}
