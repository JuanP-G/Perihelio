using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Hardware;
using Perihelio.Core.Network;
using Perihelio.Core.Settings;
using Perihelio.Core.Updates;
using Perihelio.Core.Weather;

namespace Perihelio.UI.ViewModels;

public sealed partial class SettingsViewModel(
    ScreenLight light,
    Preferences preferences,
    IWifi wifi,
    IWeather weather,
    IUpdater updater,
    SettingsActions actions) : ObservableObject, IPage
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestText))]
    private bool _isTesting;

    public bool HasSensor => light.HasSensor;

    public bool AutoBrightness
    {
        get => light.IsAutomatic;
        set
        {
            light.SetAutomatic(value);
            actions.Refresh();
        }
    }

    public string AutoBrightnessHint => HasSensor
        ? "Según la luz de la habitación"
        : "Sin sensor: se recuerda uno de día y otro de noche";

    public bool RedAtNight
    {
        get => preferences.Current.RedAtNight;
        set => Change(settings => settings with { RedAtNight = value });
    }

    public string NightFrom => Texts.Time(preferences.Current.NightFrom);

    public string NightUntilHint => HasSensor ? "Desde esa hora, en cuanto haya luz" : "A esa hora";

    public string NightUntil => Texts.Time(preferences.Current.NightUntil);

    public double NightMaximum
    {
        get => preferences.Current.NightMaximum;
        set => Change(settings => settings with { NightMaximum = value });
    }

    public double LowestNightMaximum => ClockSettings.LowestNightMaximum;

    public double HighestNightMaximum => ClockSettings.HighestNightMaximum;

    public double AlarmVolume
    {
        get => preferences.Current.AlarmVolume;
        set => Change(settings => settings with { AlarmVolume = value });
    }

    public double MinimumAlarmVolume => ClockSettings.MinimumAlarmVolume;

    public string TestText => IsTesting ? "Parar" : "Probar";

    public string Wifi => WifiViewModel.Describe(wifi);

    public string City => weather.City?.Name ?? "Sin elegir";

    public string Update => UpdatesViewModel.Describe(updater);

    public string Version => updater.Version;

    public void WifiChanged() => OnPropertyChanged(nameof(Wifi));

    public void UpdatesChanged() => OnPropertyChanged(nameof(Update));

    [RelayCommand]
    private void Test()
    {
        actions.TestAlarm();
        IsTesting = !IsTesting;
    }

    [RelayCommand]
    private void MoveNightFrom(string minutes) => ChangeNight(settings => settings with { NightFrom = Move(settings.NightFrom, minutes) });

    [RelayCommand]
    private void MoveNightUntil(string minutes) => ChangeNight(settings => settings with { NightUntil = Move(settings.NightUntil, minutes) });

    [RelayCommand]
    private void OpenWifi() => actions.ShowWifi();

    [RelayCommand]
    private void OpenCities() => actions.ShowCities();

    [RelayCommand]
    private void OpenUpdates() => actions.ShowUpdates();

    [RelayCommand]
    private void OpenAbout() => actions.ShowAbout();

    [RelayCommand]
    private void Back() => actions.Back();

    private static TimeOnly Move(TimeOnly time, string minutes) => time.AddMinutes(int.Parse(minutes, CultureInfo.InvariantCulture));

    private void ChangeNight(Func<ClockSettings, ClockSettings> change)
    {
        Change(change);
        OnPropertyChanged(nameof(NightFrom));
        OnPropertyChanged(nameof(NightUntil));
    }

    private void Change(Func<ClockSettings, ClockSettings> change)
    {
        preferences.Change(change);
        actions.Refresh();
    }
}

public sealed record SettingsActions(
    Action Back, Action Refresh, Action TestAlarm, Action ShowWifi, Action ShowCities, Action ShowUpdates, Action ShowAbout);

public sealed partial class UpdatesViewModel(IUpdater updater, UpdateSchedule schedule, Preferences preferences, Action back)
    : ObservableObject, IPage
{
    private RestartWait _wait = schedule.Wait;

    public string Version => $"Tienes la {updater.Version}";

    public string State => Describe(updater);

    /// <summary>En qué paso va, sin contar cuánto lleva bajado.</summary>
    public UpdateState Step => updater.State;

    public bool IsWorking => updater.State is UpdateState.Downloading or UpdateState.Installing;

    public double Progress => updater.State == UpdateState.Downloading ? updater.Progress : 1;

    /// <summary>Lo que trae la nueva, antes de instalarla.</summary>
    public IReadOnlyList<string> News => updater.State == UpdateState.Available ? updater.News : [];

    public string Detail => updater.State switch
    {
        UpdateState.NoSource => "Este reloj todavía no tiene de dónde bajar versiones.",
        UpdateState.Available => "Se reinicia al terminar. Tus alarmas y ajustes no se tocan.",
        UpdateState.Downloading => "Puedes seguir usando el reloj.",
        UpdateState.Installing => "No lo desenchufes.",
        UpdateState.Installed => schedule.Wait switch
        {
            RestartWait.Radio => "Espera a que apagues la radio. «Reiniciar» la apaga.",
            RestartWait.Alarm => "Hay una alarma cerca. Se reinicia cuando pase.",
            _ => "Se reinicia en un momento.",
        },
        UpdateState.Discarded => $"Ya se probó la {updater.NewVersion} y se volvió a esta. Se instalará la siguiente.",
        UpdateState.Failed or UpdateState.InstallFailed => updater.Problem switch
        {
            UpdateProblem.NothingPublished => "Todavía no hay ninguna versión publicada.",
            UpdateProblem.NotTrusted => "Lo publicado no lleva la firma del reloj, así que no se toca nada.",
            UpdateProblem.Damaged => "La descarga llegó mal y se ha borrado. Sigue la versión que tenías.",
            UpdateProblem.Storage => "No se ha podido guardar en el reloj. Sigue la versión que tenías.",
            _ => "Comprueba el wifi y vuelve a intentarlo.",
        },
        _ => "",
    };

    public string ButtonText => updater.State switch
    {
        UpdateState.Available => "Instalar",
        UpdateState.Installed => "Reiniciar",
        _ => "Buscar",
    };

    public bool CanPress => updater.State is not (UpdateState.NoSource or UpdateState.Checking or UpdateState.Downloading
        or UpdateState.Installing) && !(updater.State == UpdateState.Installed && schedule.Wait == RestartWait.Alarm);

    public string AutoHint =>
        $"Entre las {UpdateSchedule.From.Hour}:00 y las {UpdateSchedule.Until.Hour}:00, nunca cerca de una alarma";

    public bool AutoUpdate
    {
        get => preferences.Current.AutoUpdate;
        set => preferences.Change(settings => settings with { AutoUpdate = value });
    }

    public static string Describe(IUpdater updater) => updater.State switch
    {
        UpdateState.NoSource => "Sin configurar",
        UpdateState.Checking => "Buscando…",
        UpdateState.UpToDate => "Al día",
        UpdateState.Available => $"Versión {updater.NewVersion} lista",
        UpdateState.Downloading => $"Descargando… {updater.Progress * 100:0} %",
        UpdateState.Installing => "Instalando…",
        UpdateState.Installed => "Lista para reiniciar",
        UpdateState.Discarded => "La última no funcionó",
        // Antes de la primera no falla nada: es que no hay otra.
        UpdateState.Failed when updater.Problem == UpdateProblem.NothingPublished => "Al día",
        UpdateState.Failed => "No se ha podido buscar",
        UpdateState.InstallFailed => "No se ha podido instalar",
        _ => "Sin comprobar",
    };

    [RelayCommand]
    private void Press()
    {
        if (updater.State == UpdateState.Available)
        {
            updater.Install();
        }
        else if (updater.State == UpdateState.Installed)
        {
            schedule.RestartNow();
        }
        else
        {
            updater.Check();
        }
    }

    public void Update() => OnPropertyChanged(string.Empty);

    /// <summary>La radio se apaga y las alarmas pasan sin que cambie nada en la actualización.</summary>
    public void Tick()
    {
        if (_wait != schedule.Wait)
        {
            _wait = schedule.Wait;
            Update();
        }
    }

    [RelayCommand]
    private void Back() => back();
}

public sealed partial class AboutViewModel(IClockHardware hardware, IUpdater updater, Action back) : ObservableObject, IPage
{
    public string Version => updater.Version;

    public string Light => hardware.Light is { } light ? $"Nivel {light:0}" : "No responde";

    public string Clock => hardware.IsTimeSynced ? "Comprobada por internet" : "Sin comprobar";

    public void Update() => OnPropertyChanged(nameof(Light));

    [RelayCommand]
    private void Back() => back();
}
