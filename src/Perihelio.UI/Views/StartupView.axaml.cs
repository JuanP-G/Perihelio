using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Immutable;
using Perihelio.UI.Touch;

namespace Perihelio.UI.Views;

/// <summary>
/// Lo primero que se ve: el logo se dibuja una vez y deja paso a la hora. Va sobre el mismo cielo que tendrá la
/// hora, así que a oscuras sale en rojo sobre negro y no deslumbra.
/// </summary>
public sealed partial class StartupView : UserControl
{
    private const double DrawingTime = 1700;
    private const double LeavingTime = 450;

    private readonly Glide _drawing;
    private readonly Glide _leaving;

    public StartupView()
    {
        InitializeComponent();
        _drawing = new Glide(this, done =>
        {
            Mark.Progress = done;
            Words.Opacity = Math.Clamp((done - 0.7) / 0.25, 0, 1);
        });

        // Primero se va el dibujo y luego el fondo, para que el logo y la hora no se vean uno encima del otro.
        _leaving = new Glide(this, gone =>
        {
            Drawing.Opacity = 1 - Math.Clamp(gone / 0.6, 0, 1);
            Opacity = 1 - Math.Clamp((gone - 0.6) / 0.4, 0, 1);
        });
        _drawing.Jump(0);
        PointerPressed += (_, e) =>
        {
            e.Handled = true;
            Leave();
        };
    }

    /// <summary>Pone el fondo y la versión. Antes del primer dibujo, o se vería un momento la hora debajo.</summary>
    public void Paint(Palette palette, string version)
    {
        Version.Text = version;
        Background = new ImmutableLinearGradientBrush(
            [new ImmutableGradientStop(0, palette.Top), new ImmutableGradientStop(1, palette.Bottom)],
            startPoint: new RelativePoint(0, 0, RelativeUnit.Relative),
            endPoint: new RelativePoint(1, 0.6, RelativeUnit.Relative));
    }

    public void Play() => _drawing.To(1, DrawingTime, Leave);

    /// <summary>Se quita ya, sin despedirse: hay algo más urgente que enseñar.</summary>
    public void Close()
    {
        _drawing.Jump(1);
        _leaving.Jump(1);
        IsVisible = false;
    }

    private void Leave() => _leaving.To(1, LeavingTime, Close);
}
