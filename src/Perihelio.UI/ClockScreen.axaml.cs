using System.ComponentModel;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Perihelio.UI.Touch;
using Perihelio.UI.ViewModels;

namespace Perihelio.UI;

/// <summary>
/// Toda la interfaz del reloj en un control. No es una ventana a propósito: en el reloj no hay ventanas, y
/// así vale lo mismo para el PC, Linux y Android.
/// </summary>
public sealed partial class ClockScreen : UserControl
{
    private const double ScreenHeight = 480;

    /// <summary>En las páginas con lista, el panel solo baja si se tira desde el borde de arriba.</summary>
    private const double TopEdge = 40;

    /// <summary>Desde qué distancia entra una página.</summary>
    private const double Entrance = 90;

    /// <summary>Casi 3 milímetros.</summary>
    private const double NearEnough = 26;

    private const double SwipeDistance = 90;
    private const double SwipeSpeed = 500;

    private readonly ClockViewModel _clock;
    private readonly DispatcherTimer _timer;
    private readonly Glide _sheet;
    private readonly Glide _page;
    private object _shown;
    private bool _isEntering;

    public ClockScreen(ClockViewModel clock)
    {
        _clock = clock;
        ApplyPalette();
        InitializeComponent();
        Startup.Paint(clock.Palette, clock.Version);
        if (Glide.IsEnabled)
        {
            Styles.Add(new Transitions());
        }

        DataContext = clock;

        var sheetPlace = new TranslateTransform();
        var pagePlace = new TranslateTransform();
        Sheet.RenderTransform = sheetPlace;
        PageHost.RenderTransform = pagePlace;
        _page = new Glide(this, x =>
        {
            pagePlace.X = x;
            PageHost.Opacity = _isEntering ? 1 - Math.Abs(x / Entrance) : 1;
        });
        _shown = clock.Page;
        _sheet = new Glide(this, y =>
        {
            sheetPlace.Y = y;
            Sheet.IsVisible = y > -ScreenHeight;
            clock.PanelCovers(Sheet.IsVisible);
        });
        _sheet.Jump(-ScreenHeight);

        clock.PropertyChanged += OnClockChanged;
        AddHandler(PointerPressedEvent, (_, _) => clock.Touched(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, (_, _) => clock.Touched(), RoutingStrategies.Tunnel, handledEventsToo: true);
        new Swipes(Stage, Begin, TapNearby).Attach();

        _timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Normal, (_, _) => clock.Refresh());
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        _timer.Start();
        if (_clock.Page is RingingViewModel)
        {
            Startup.Close();
        }
        else if (Startup.IsVisible)
        {
            Startup.Paint(_clock.Palette, _clock.Version);
            Startup.Play();
        }
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        _timer.Stop();
        base.OnUnloaded(e);
    }

    private void OnClockChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ClockViewModel.Palette))
        {
            ApplyPalette();
        }
        else if (e.PropertyName == nameof(ClockViewModel.Page))
        {
            EnterPage();
        }
        else if (e.PropertyName == nameof(ClockViewModel.IsPanelOpen))
        {
            SettleSheet();
        }
    }

    /// <summary>
    /// La página nueva entra por el lado en el que está. No se dibujan las dos a la vez, que en el reloj
    /// costaría el doble. La alarma aparece en el acto, y detrás del panel no hace falta mover nada.
    /// </summary>
    private void EnterPage()
    {
        if (_clock.Page is RingingViewModel)
        {
            Startup.Close();
        }

        var side = Math.Sign(Place(_clock.Page) - Place(_shown));
        var isStill = _clock.IsPanelOpen || _clock.Page is RingingViewModel || _shown is RingingViewModel;
        _shown = _clock.Page;
        _isEntering = true;
        _page.Jump(isStill ? 0 : side * Entrance);
        _page.To(0, 240);

        // De izquierda a derecha: las alarmas, la hora y todo lo demás, cada vez más adentro.
        static double Place(object page) => page switch
        {
            AlarmListViewModel => -3,
            AlarmEditViewModel => -2,
            AlarmSoundViewModel => -1,
            HomeViewModel => 0,
            RadioViewModel or SettingsViewModel or WeatherViewModel => 1,
            WifiPasswordViewModel => 3,
            _ => 2,
        };
    }

    private void SettleSheet() => _sheet.To(_clock.IsPanelOpen ? 0 : -ScreenHeight);

    private IDrag? Begin(Point start, Vector total, Visual source, PointerType pointer)
    {
        if (_clock.Page is RingingViewModel)
        {
            return null;
        }

        var isVertical = Math.Abs(total.Y) > Math.Abs(total.X);
        if (_clock.IsPanelOpen)
        {
            return isVertical ? new SheetDrag(this) : null;
        }

        if (!isVertical)
        {
            return new PageDrag(this);
        }

        if (total.Y > 0 && (_clock.Page is HomeViewModel || start.Y < TopEdge))
        {
            return new SheetDrag(this);
        }

        return pointer == PointerType.Mouse && source.FindAncestorOfType<ScrollViewer>(includeSelf: true) is { } list
            ? new ListDrag(list)
            : null;
    }

    /// <summary>
    /// Un dedo no acierta como un ratón: si cae al lado de un botón, cuenta el más cercano. Con la alarma sonando no,
    /// para no pararla sin querer.
    /// </summary>
    private void TapNearby(Point point, Visual source)
    {
        if (_clock.Page is RingingViewModel || Startup.IsVisible
            || source.GetSelfAndVisualAncestors().Any(control => control is Button or IOwnsDrag))
        {
            return;
        }

        var near = (_clock.IsPanelOpen ? (Visual)Sheet : PageHost).GetVisualDescendants().OfType<Button>()
            .Where(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled)
            .Select(button => (Button: button, Distance: DistanceTo(button, point)))
            .Where(found => found.Distance <= NearEnough)
            .OrderBy(found => found.Distance)
            .FirstOrDefault().Button;
        if (near is null)
        {
            return;
        }

        switch (ControlAutomationPeer.CreatePeerForElement(near))
        {
            case IToggleProvider toggle:
                toggle.Toggle();
                break;
            case IInvokeProvider button:
                button.Invoke();
                break;
        }
    }

    /// <summary>Hasta lo que se ve del botón: en una lista puede estar medio escondido.</summary>
    private double DistanceTo(Button button, Point point)
    {
        var place = PlaceOf(button);
        if (button.FindAncestorOfType<ScrollViewer>() is { } list)
        {
            place = place.Intersect(PlaceOf(list));
        }

        return place.Width <= 0 || place.Height <= 0
            ? double.PositiveInfinity
            : Math.Max(
                Math.Max(place.Left - point.X, point.X - place.Right),
                Math.Max(place.Top - point.Y, point.Y - place.Bottom));

        Rect PlaceOf(Visual control) =>
            control.TransformToVisual(Stage) is { } matrix ? new Rect(control.Bounds.Size).TransformToAABB(matrix) : default;
    }

    private void ApplyPalette()
    {
        var palette = _clock.Palette;
        Resources["Surface"] = new ImmutableSolidColorBrush(palette.Surface);
        Resources["Card"] = new ImmutableSolidColorBrush(palette.Card);
        Resources["Ink"] = new ImmutableSolidColorBrush(palette.Ink);
        Resources["Soft"] = new ImmutableSolidColorBrush(palette.Soft);
        Resources["Muted"] = new ImmutableSolidColorBrush(palette.Muted);
        Resources["Line"] = new ImmutableSolidColorBrush(palette.Line);
        Resources["Heart"] = new ImmutableSolidColorBrush(palette.Heart);
        Resources["Sun"] = new ImmutableSolidColorBrush(palette.Sun);
        Resources["Accent"] = new ImmutableSolidColorBrush(palette.Accent);
    }

    /// <summary>El panel sigue al dedo, y al soltarlo se abre o se cierra.</summary>
    private sealed class SheetDrag(ClockScreen screen) : IDrag
    {
        private readonly double _start = screen._sheet.Value;

        public void Move(Vector total) => screen._sheet.Jump(Math.Clamp(_start + total.Y, -ScreenHeight, 0));

        public void End(Vector total, Vector velocity)
        {
            // Si la alarma ha empezado a sonar con el dedo puesto, el panel no puede taparla.
            var open = screen._clock.Page is not RingingViewModel && (Math.Abs(velocity.Y) > SwipeSpeed
                ? velocity.Y > 0
                : screen._sheet.Value > (_start < 0 ? -ScreenHeight * 0.7 : -ScreenHeight * 0.3));
            screen._clock.IsPanelOpen = open;
            screen.SettleSheet();
        }
    }

    /// <summary>La página acompaña un poco al dedo y, si el gesto vale, entra la siguiente.</summary>
    private sealed class PageDrag(ClockScreen screen) : IDrag
    {
        public void Move(Vector total)
        {
            screen._isEntering = false;
            screen._page.Jump(total.X * (screen._clock.CanSwipe(toLeft: total.X < 0) ? 0.45 : 0.1));
        }

        public void End(Vector total, Vector velocity)
        {
            var toLeft = total.X < 0;
            var isFast = Math.Abs(velocity.X) > SwipeSpeed && velocity.X < 0 == toLeft;
            if ((Math.Abs(total.X) > SwipeDistance || isFast) && screen._clock.CanSwipe(toLeft))
            {
                screen._clock.Swipe(toLeft);
            }

            screen._page.To(0);
        }
    }
}
