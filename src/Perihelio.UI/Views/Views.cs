using Avalonia;
using Avalonia.Controls;
using Perihelio.UI.Touch;
using Perihelio.UI.ViewModels;

namespace Perihelio.UI.Views;

// No tienen lógica propia: lo que enseñan y lo que hacen está en su modelo.

public sealed partial class HomeView : UserControl
{
    public HomeView() => InitializeComponent();
}

public sealed partial class PanelView : UserControl
{
    public PanelView() => InitializeComponent();
}

public sealed partial class WeatherView : UserControl
{
    public WeatherView() => InitializeComponent();
}

public sealed partial class CityListView : UserControl
{
    public CityListView() => InitializeComponent();
}

public sealed partial class AlarmSoundView : UserControl
{
    public AlarmSoundView() => InitializeComponent();
}

public sealed partial class WifiView : UserControl
{
    public WifiView() => InitializeComponent();
}

public sealed partial class WifiPasswordView : UserControl
{
    public WifiPasswordView() => InitializeComponent();
}

public sealed partial class AlarmListView : UserControl
{
    public AlarmListView() => InitializeComponent();
}

public sealed partial class AlarmEditView : UserControl
{
    public AlarmEditView() => InitializeComponent();
}

public sealed partial class RingingView : UserControl
{
    public RingingView() => InitializeComponent();
}

public sealed partial class RadioView : UserControl
{
    public RadioView()
    {
        InitializeComponent();

        // Cada lista se empieza por arriba, no por donde iba la anterior, y entra por el lado de su pestaña.
        var shown = 0.0;
        List.PropertyChanged += (_, change) =>
        {
            if (change.Property == ItemsControl.ItemsSourceProperty && DataContext is RadioViewModel radio)
            {
                var side = Math.Sign(radio.Place - shown);
                shown = radio.Place;
                Scroll.Offset = default;
                if (side != 0 && IsLoaded)
                {
                    Motion.Enter(List, new Vector(side * 60, 0));
                }
            }
        };
    }
}

public sealed partial class StationSearchView : UserControl
{
    public StationSearchView() => InitializeComponent();
}

public sealed partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();
}

public sealed partial class UpdatesView : UserControl
{
    public UpdatesView() => InitializeComponent();
}

public sealed partial class AboutView : UserControl
{
    public AboutView() => InitializeComponent();
}
