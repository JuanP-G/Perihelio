using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Hardware;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;
using Perihelio.Core.Updates;

namespace Perihelio.UI.ViewModels;

/// <summary>El panel que baja al deslizar: lo que se cambia a menudo, a un gesto de distancia.</summary>
public sealed partial class PanelViewModel(
    ScreenLight light, Preferences preferences, RadioControl radio, IUpdater updater, Action refresh, Action<PanelTarget> go) : ObservableObject
{
    private (string, double, double, bool, double, bool, bool, string) _seen;

    [ObservableProperty]
    private string _time = "";

    public double Brightness
    {
        get => light.Brightness;
        set
        {
            light.SetBrightness(value);
            refresh();
        }
    }

    public double MaximumBrightness => light.Maximum;

    public bool HasSensor => light.HasSensor;

    public bool IsAutomatic
    {
        get => light.IsAutomatic;
        set
        {
            light.SetAutomatic(value);
            refresh();
        }
    }

    public double Volume
    {
        get => preferences.Current.Volume;
        set
        {
            preferences.Change(settings => settings with { Volume = value });
            refresh();
        }
    }

    public bool IsNight
    {
        get => light.IsNight;
        set
        {
            if (value != light.IsNight)
            {
                light.ToggleNight();
                refresh();
            }
        }
    }

    public bool IsRadioOn
    {
        get => radio.IsOn;
        set
        {
            if (value != radio.IsOn && !radio.Toggle())
            {
                go(PanelTarget.Radio);
            }

            // Si no había emisora que poner, el botón vuelve a su sitio.
            OnPropertyChanged();
        }
    }

    public string RadioSwitch => radio.IsOn ? "Radio on" : "Radio off";

    /// <summary>Arriba a la derecha: lo que suena o, si no suena nada, que hay una versión esperando.</summary>
    public string Notice => Station.Length > 0 ? Station
        : updater.State is UpdateState.Available or UpdateState.Installed ? UpdatesViewModel.Describe(updater)
        : "";

    private string Station => radio.Player.State switch
    {
        RadioState.Connecting or RadioState.Playing => radio.Player.Station?.Name ?? "",
        RadioState.Failed => radio.Player.Problem,
        _ => "",
    };

    public void Update(string time)
    {
        Time = time;
        var seen = (time, Brightness, MaximumBrightness, IsAutomatic, Volume, IsNight, radio.IsOn, Notice);
        if (seen != _seen || HasSensor != _hadSensor)
        {
            _seen = seen;
            _hadSensor = HasSensor;
            OnPropertyChanged(string.Empty);
        }
    }

    private bool _hadSensor;

    [RelayCommand]
    private void OpenAlarms() => go(PanelTarget.Alarms);

    [RelayCommand]
    private void OpenRadio() => go(PanelTarget.Radio);

    [RelayCommand]
    private void OpenSettings() => go(PanelTarget.Settings);

    [RelayCommand]
    private void Close() => go(PanelTarget.None);
}

public enum PanelTarget
{
    None,
    Alarms,
    Radio,
    Settings,
}
