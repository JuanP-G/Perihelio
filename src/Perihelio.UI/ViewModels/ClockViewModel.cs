using CommunityToolkit.Mvvm.ComponentModel;
using Perihelio.Core.Alarms;
using Perihelio.Core.Audio;
using Perihelio.Core.Hardware;
using Perihelio.Core.Network;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;
using Perihelio.Core.Updates;
using Perihelio.Core.Weather;

namespace Perihelio.UI.ViewModels;

/// <summary>Las piezas del reloj, ya montadas para el aparato en el que va.</summary>
public sealed record ClockParts(
    TimeProvider Time,
    AlarmEngine Alarms,
    IClockHardware Hardware,
    IWifi Wifi,
    IWeather Weather,
    IRadio Radio,
    Preferences Preferences,
    IUpdater Updater);

/// <summary>
/// La pantalla entera: qué página se ve, con qué colores y con cuánto brillo. Quien la aloja llama a
/// <see cref="Refresh"/> una vez por segundo; solo se redibuja algo cuando cambia de verdad.
/// </summary>
public sealed partial class ClockViewModel : ObservableObject
{
    private const double VolumeStep = 0.05;

    private static readonly TimeSpan BackHomeAfter = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ShowVolumeFor = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan TestAlarmFor = TimeSpan.FromSeconds(6);

    private readonly ClockParts _parts;
    private readonly ScreenLight _light;
    private readonly RadioControl _radio;
    private readonly AlarmRinger _ringer;
    private readonly UpdateSchedule _updates;
    private readonly HomeViewModel _home;
    private long _lastTouch;
    private long? _volumeShownAt;
    private long? _testStartedAt;
    private double? _brightness;

    [ObservableProperty]
    private ObservableObject _page;

    [ObservableProperty]
    private Palette _palette = Palette.Dark;

    [ObservableProperty]
    private bool _isPanelOpen;

    /// <summary>El aviso que sale al tocar los botones de volumen.</summary>
    [ObservableProperty]
    private bool _isVolumeShown;

    [ObservableProperty]
    private double _volume;

    public ClockViewModel(ClockParts parts)
    {
        _parts = parts;
        _light = new ScreenLight(parts.Time, parts.Hardware, parts.Preferences);
        _radio = new RadioControl(parts.Radio, new SleepTimer(parts.Time, parts.Radio), parts.Preferences);
        _ringer = new AlarmRinger(parts.Time, parts.Hardware, parts.Radio, parts.Preferences);
        _updates = new UpdateSchedule(
            parts.Time, parts.Updater, parts.Preferences, parts.Alarms, parts.Radio, parts.Hardware);
        _home = new HomeViewModel(ShowAlarms, ShowWeather, ShowRadio);
        Panel = new PanelViewModel(_light, parts.Preferences, _radio, parts.Updater, Refresh, LeavePanel);
        _page = _home;
        _lastTouch = parts.Time.GetTimestamp();

        parts.Alarms.Changed += (_, _) => OnAlarmsChanged();
        parts.Weather.Changed += (_, _) =>
        {
            (Page as WeatherViewModel)?.Update();
            UpdateScreen();
        };
        parts.Radio.Changed += (_, _) =>
        {
            _ringer.Tick();
            (Page as UpdatesViewModel)?.Tick();
            UpdateScreen();
        };
        parts.Wifi.Changed += (_, _) =>
        {
            (Page as WifiViewModel)?.Update();
            (Page as SettingsViewModel)?.WifiChanged();
        };
        parts.Updater.Changed += (_, _) =>
        {
            (Page as UpdatesViewModel)?.Update();
            (Page as SettingsViewModel)?.UpdatesChanged();
            UpdateScreen();
        };
        parts.Preferences.Changed += (_, _) => ApplyVolume();
        parts.Hardware.SensorsChanged += (_, _) => Refresh();
        parts.Hardware.ButtonPressed += (_, button) => OnButton(button);
        ApplyVolume();
        Refresh();
    }

    public PanelViewModel Panel { get; }

    public string Version => _parts.Updater.Version;

    public void Refresh()
    {
        _parts.Alarms.Tick();
        _parts.Weather.Tick();
        _parts.Preferences.Tick();
        _radio.Tick();
        _ringer.Tick();
        _updates.Tick();
        (Page as UpdatesViewModel)?.Tick();
        _light.Tick();

        // Una alarma se tiene que ver bien aunque la habitación esté a oscuras.
        var brightness = _parts.Alarms.IsRinging ? 1 : _light.Brightness;
        if (brightness != _brightness)
        {
            _brightness = brightness;
            _parts.Hardware.SetBrightness(brightness);
        }

        if (_volumeShownAt is { } shownAt && _parts.Time.GetElapsedTime(shownAt) > ShowVolumeFor)
        {
            _volumeShownAt = null;
            IsVolumeShown = false;
        }

        if (_testStartedAt is { } startedAt && _parts.Time.GetElapsedTime(startedAt) > TestAlarmFor)
        {
            StopTest();
        }

        UpdateScreen();
        if ((Page != _home || IsPanelOpen) && Page is not RingingViewModel
            && _parts.Time.GetElapsedTime(_lastTouch) > BackHomeAfter)
        {
            IsPanelOpen = false;
            Show(_home);
        }
    }

    /// <summary>Alguien ha tocado la pantalla: se vuelve a contar el tiempo para volver a la hora.</summary>
    public void Touched() => _lastTouch = _parts.Time.GetTimestamp();

    /// <summary>El panel tapa algo de la pantalla, aunque sea a medio bajar.</summary>
    public void PanelCovers(bool covers) => _home.IsCovered = covers;

    public bool CanSwipe(bool toLeft) => Page switch
    {
        HomeViewModel => true,
        AlarmListViewModel => true,
        RingingViewModel => false,
        _ => !toLeft,
    };

    /// <summary>Las alarmas están a la izquierda de la hora y la radio a la derecha.</summary>
    /// <param name="toLeft">Hacia dónde va el dedo.</param>
    public void Swipe(bool toLeft)
    {
        if (!CanSwipe(toLeft))
        {
            return;
        }

        if (Page == _home)
        {
            if (toLeft)
            {
                ShowRadio();
            }
            else
            {
                ShowAlarms();
            }
        }
        else
        {
            (Page as IPage)?.BackCommand.Execute(null);
        }
    }

    private void UpdateScreen()
    {
        var now = _parts.Time.GetLocalNow();
        var scene = Scene.For(_parts.Weather.Report, TimeOnly.FromDateTime(now.DateTime), _light.IsNight);
        Palette = scene.Palette;
        _home.Update(now, _parts.Hardware.IsTimeSynced, _parts.Alarms, _parts.Time.LocalTimeZone, _parts.Weather, scene);
        _home.NowPlaying = _radio.IsOn ? _parts.Radio.Station!.Name : "";
        Panel.Update(_home.Time);

        switch (Page)
        {
            case RingingViewModel ringing:
                ringing.Update(now, _ringer.Source);
                break;
            case RadioViewModel radio:
                radio.Update();
                break;
            case AboutViewModel about:
                about.Update();
                break;
        }
    }

    private void OnAlarmsChanged()
    {
        if (_parts.Alarms.IsRinging && Page is not RingingViewModel)
        {
            StopTest(resumesRadio: false);
            _parts.Radio.Stop();
            IsPanelOpen = false;
            Page = new RingingViewModel(_parts.Alarms, _parts.Time.GetLocalNow());
        }
        else if (!_parts.Alarms.IsRinging && Page is RingingViewModel)
        {
            Page = _home;
        }

        if (_parts.Alarms.IsRinging)
        {
            _ringer.Start(_parts.Alarms.Current);
        }
        else
        {
            _ringer.Stop();
        }

        UpdateScreen();
    }

    /// <summary>
    /// Con la alarma sonando, el volumen la pospone y el de silencio la para, sin mirar la pantalla. Si no
    /// suena, el volumen es el volumen, y el de silencio calla la radio o quita una alarma pospuesta.
    /// </summary>
    private void OnButton(HardwareButton button)
    {
        if (button == HardwareButton.Mute)
        {
            if (!_parts.Alarms.IsRinging && _radio.IsOn)
            {
                _parts.Radio.Stop();
            }
            else if (_parts.Alarms.IsRinging || _parts.Alarms.SnoozedUntil is not null)
            {
                _parts.Alarms.Stop();
            }
        }
        else if (_parts.Alarms.IsRinging)
        {
            _parts.Alarms.Snooze();
        }
        else
        {
            var step = button == HardwareButton.VolumeUp ? VolumeStep : -VolumeStep;
            _parts.Preferences.Change(settings => settings with
            {
                Volume = Math.Round(Math.Clamp(settings.Volume + step, 0, 1), 2),
            });

            // En el panel ya se ve moverse la barra.
            IsVolumeShown = !IsPanelOpen;
            _volumeShownAt = _parts.Time.GetTimestamp();
        }

        Refresh();
    }

    private void ApplyVolume() => _parts.Radio.Volume = Volume = _parts.Preferences.Current.Volume;

    private void Show(ObservableObject page)
    {
        StopTest();
        Page = page;
    }

    private void ShowHome() => Show(_home);

    private void ShowAlarms() => Show(new AlarmListViewModel(_parts.Alarms, ShowHome, ShowEditor));

    private void ShowRadio() => Show(new RadioViewModel(_parts.Time, _radio, ShowHome, ShowSearch));

    private void ShowSearch() => Show(new StationSearchViewModel(PlayFound, ShowRadio));

    private void PlayFound(Station station)
    {
        _radio.Play(station);
        ShowRadio();
    }

    /// <summary>Sin ciudad no hay tiempo que enseñar: primero se elige.</summary>
    private void ShowWeather() => Show(_parts.Weather.City is null
        ? new CityListViewModel(_parts.Weather, ShowHome)
        : new WeatherViewModel(_parts.Weather, _parts.Time, ShowHome, () => Show(new CityListViewModel(_parts.Weather, ShowWeather))));

    private void ShowEditor(Alarm? alarm) => Show(new AlarmEditViewModel(
        _parts.Alarms, alarm, TimeOnly.FromDateTime(_parts.Time.GetLocalNow().DateTime), ShowSounds, ShowAlarms));

    private void ShowSounds(AlarmEditViewModel alarm)
    {
        Show(new AlarmSoundViewModel(alarm, _radio.Favorites, StartTest, Search, () => Show(alarm)));

        void Search() => Show(new StationSearchViewModel(station =>
        {
            alarm.Station = station.Name;
            ShowSounds(alarm);
        }, () => ShowSounds(alarm)));
    }

    public void ShowUpdates()
    {
        if (Page is RingingViewModel)
        {
            return;
        }

        IsPanelOpen = false;
        Show(new UpdatesViewModel(_parts.Updater, _updates, _parts.Preferences, ShowSettings));
    }

    private void ShowSettings() => Show(new SettingsViewModel(
        _light, _parts.Preferences, _parts.Wifi, _parts.Weather, _parts.Updater,
        new SettingsActions(
            ShowHome,
            Refresh,
            ToggleTest,
            ShowWifi,
            () => Show(new CityListViewModel(_parts.Weather, ShowSettings)),
            ShowUpdates,
            () => Show(new AboutViewModel(_parts.Hardware, _parts.Updater, ShowSettings)))));

    private void ShowWifi() => Show(new WifiViewModel(
        _parts.Wifi, network => Show(new WifiPasswordViewModel(_parts.Wifi, network, ShowWifi)), ShowSettings));

    private void LeavePanel(PanelTarget target)
    {
        switch (target)
        {
            case PanelTarget.Alarms:
                ShowAlarms();
                break;
            case PanelTarget.Radio:
                ShowRadio();
                break;
            case PanelTarget.Settings:
                ShowSettings();
                break;
        }

        IsPanelOpen = false;
    }

    private void ToggleTest()
    {
        if (_testStartedAt is not null)
        {
            StopTest();
            return;
        }

        StartTest(AlarmTone.Default);
    }

    private void StartTest(AlarmTone tone)
    {
        _testStartedAt = _parts.Time.GetTimestamp();
        _radio.Pause();
        _parts.Hardware.StartAlarm(tone, _parts.Preferences.Current.AlarmVolume);
    }

    private void StopTest(bool resumesRadio = true)
    {
        if (_testStartedAt is null)
        {
            return;
        }

        _testStartedAt = null;
        _parts.Hardware.StopAlarm();
        _radio.Resume(resumesRadio);
        if (Page is SettingsViewModel settings)
        {
            settings.IsTesting = false;
        }
    }
}
