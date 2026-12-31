using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Perihelio.UI.Touch;

namespace Perihelio.UI.Controls;

/// <summary>Una barra gruesa que se llena, para brillo y volumen: se acierta sin mirar.</summary>
public sealed class LevelSlider : Control, IOwnsDrag
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<LevelSlider, double>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<LevelSlider, double>(nameof(Minimum));

    /// <summary>Lo que vale con la barra llena.</summary>
    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<LevelSlider, double>(nameof(Maximum), 1);

    public static readonly StyledProperty<Geometry?> IconProperty =
        AvaloniaProperty.Register<LevelSlider, Geometry?>(nameof(Icon));

    public static readonly StyledProperty<IBrush?> TrackProperty =
        AvaloniaProperty.Register<LevelSlider, IBrush?>(nameof(Track));

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<LevelSlider, IBrush?>(nameof(Fill));

    /// <summary>El icono y el número donde la barra está llena.</summary>
    public static readonly StyledProperty<IBrush?> OnFillProperty =
        AvaloniaProperty.Register<LevelSlider, IBrush?>(nameof(OnFill));

    public static readonly StyledProperty<IBrush?> OnTrackProperty =
        AvaloniaProperty.Register<LevelSlider, IBrush?>(nameof(OnTrack));

    private const double Radius = 24;

    /// <summary>Lo que tiembla un dedo al tocar.</summary>
    private const double Slack = 8;

    private readonly Glide _filled;
    private Point? _pressedAt;
    private bool _isFollowing;

    static LevelSlider() => AffectsRender<LevelSlider>(
        ValueProperty, MinimumProperty, MaximumProperty, IconProperty, TrackProperty, FillProperty, OnFillProperty, OnTrackProperty);

    public LevelSlider() => _filled = new Glide(this, _ => InvalidateVisual());

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public Geometry? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public IBrush? Track
    {
        get => GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public IBrush? OnFill
    {
        get => GetValue(OnFillProperty);
        set => SetValue(OnFillProperty, value);
    }

    public IBrush? OnTrack
    {
        get => GetValue(OnTrackProperty);
        set => SetValue(OnTrackProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var area = new Rect(Bounds.Size);
        var filled = new Rect(0, 0, area.Width * _filled.Value, area.Height);
        using (context.PushClip(new RoundedRect(area, Radius)))
        {
            context.FillRectangle(Track ?? Brushes.Gray, area);
            context.FillRectangle(Fill ?? Brushes.White, filled);

            // Dos veces, cada una recortada a su lado: así el icono y el número cambian de color por donde
            // va la barra y se leen siempre.
            using (context.PushClip(filled))
            {
                DrawContent(context, area, OnFill);
            }

            using (context.PushClip(new Rect(filled.Right, 0, area.Width - filled.Width, area.Height)))
            {
                DrawContent(context, area, OnTrack);
            }
        }
    }

    /// <summary>
    /// Solo lo horizontal: si no, al bajar por una lista o al cerrar el panel empezando encima de la barra se
    /// cambiaría el volumen sin querer.
    /// </summary>
    public bool Owns(Vector total) => _isFollowing || Math.Abs(total.X) >= Math.Abs(total.Y);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty || change.Property == MaximumProperty)
        {
            // Con el dedo encima va pegada a él; si no, se desliza hasta su sitio.
            var filled = Math.Clamp(Value / Maximum, 0, 1);
            if (_isFollowing || !IsLoaded)
            {
                _filled.Jump(filled);
            }
            else
            {
                _filled.To(filled);
            }
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _isFollowing = false;
        _pressedAt = e.GetPosition(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_pressedAt is not { } start)
        {
            return;
        }

        var total = e.GetPosition(this) - start;
        if (!_isFollowing)
        {
            if (Math.Abs(total.Y) > Slack && !Owns(total))
            {
                _pressedAt = null;
                return;
            }

            if (Math.Abs(total.X) <= Slack || !Owns(total))
            {
                return;
            }

            _isFollowing = true;
            e.Pointer.Capture(this);
        }

        // Que la lista en la que está no se mueva a la vez.
        e.PreventGestureRecognition();
        Follow(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_pressedAt is not null)
        {
            Follow(e);
        }

        _pressedAt = null;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _pressedAt = null;
    }

    private void Follow(PointerEventArgs e) =>
        SetCurrentValue(ValueProperty, Math.Round(Math.Clamp(e.GetPosition(this).X / Bounds.Width * Maximum, Minimum, Maximum), 2));

    private void DrawContent(DrawingContext context, Rect area, IBrush? brush)
    {
        if (Icon is { } icon)
        {
            var pen = new Pen(brush, 2.6, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            using (context.PushTransform(Matrix.CreateTranslation(24, (area.Height - 32) / 2)))
            {
                context.DrawGeometry(null, pen, icon);
            }
        }

        var text = new FormattedText(
            Maximum < 1 && Value >= Maximum ? $"{Value * 100:0} % máx." : $"{Value * 100:0} %", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(TextElementFont(), weight: FontWeight.Medium), 24, brush);
        context.DrawText(text, new Point(area.Width - text.Width - 26, (area.Height - text.Height) / 2));
    }

    private FontFamily TextElementFont() => GetValue(Avalonia.Controls.Documents.TextElement.FontFamilyProperty);
}
