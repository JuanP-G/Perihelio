using Avalonia.Threading;
using Perihelio.Core.Alarms;
using Perihelio.Core.Audio;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;
using Perihelio.Core.Weather;
using Perihelio.UI;
using Perihelio.UI.ViewModels;

namespace Perihelio.Desktop;

/// <summary>Lo que sigue estando después de apagar el reloj: lo guardado y el aparato en sí.</summary>
public sealed record SimulatedDevice(
    IAlarmStore Alarms, ICityStore City, ISettingsStore Settings, IWeatherSource Weather, IStreamDecoder Decoder, ISpeaker Speaker);

/// <summary>El reloj desde que se enciende hasta que se apaga. Reiniciar es cerrar este y crear otro.</summary>
public sealed class SimulatedClock : IDisposable
{
    private readonly AlarmSound _sound;
    private readonly RadioPlayer _radio;
    private readonly Preferences _preferences;

    public SimulatedClock(SimulatedDevice device, SimulatedTime time, SimulatedUpdater updater)
    {
        _sound = new AlarmSound(device.Speaker);
        _radio = new RadioPlayer(device.Decoder, device.Speaker, action => Dispatcher.UIThread.Post(action));
        _preferences = new Preferences(TimeProvider.System, device.Settings);
        Hardware = new SimulatedHardware(_sound);
        Engine = new AlarmEngine(time, device.Alarms);
        Weather = new SimulatedWeather(new WeatherService(TimeProvider.System, device.Weather, device.City));
        Model = new ClockViewModel(new ClockParts(
            time, Engine, Hardware, new SimulatedWifi((work, wait) => DispatcherTimer.RunOnce(work, wait)), Weather, _radio, _preferences, updater));
        Screen = new ClockScreen(Model);
    }

    public SimulatedHardware Hardware { get; }

    public AlarmEngine Engine { get; }

    public SimulatedWeather Weather { get; }

    public ClockViewModel Model { get; }

    public ClockScreen Screen { get; }

    public void Dispose()
    {
        _radio.Dispose();
        _sound.Dispose();
        _preferences.SaveNow();
    }
}
