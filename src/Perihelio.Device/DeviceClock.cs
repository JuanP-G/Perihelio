using Avalonia.Threading;
using Perihelio.Core.Alarms;
using Perihelio.Core.Audio;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;
using Perihelio.Core.Updates;
using Perihelio.Core.Weather;
using Perihelio.UI;
using Perihelio.UI.ViewModels;

namespace Perihelio.Device;

/// <summary>El reloj de verdad, con todas sus piezas montadas.</summary>
public sealed class DeviceClock : IDisposable
{
    private readonly AlarmSound _alarm;
    private readonly RadioPlayer _radio;
    private readonly Preferences _preferences;
    private readonly DeviceHardware _hardware;
    private readonly OnlineUpdater _updater;

    /// <param name="close">Cierra el programa; arranque.sh lo vuelve a abrir, ya con la versión nueva si la hay.</param>
    public DeviceClock(DeviceFiles files, DeviceInput input, Action close)
    {
        var time = new DeviceTime();
        var speaker = new AlsaSpeaker();
        _alarm = new AlarmSound(speaker);
        _radio = new RadioPlayer(new FfmpegDecoder(), speaker, Post);
        _preferences = new Preferences(time, new JsonSettingsStore(Path.Combine(files.Data, "ajustes.json")));
        _hardware = new DeviceHardware(files, input, _alarm, Post);
        _updater = OnlineUpdater.Create(close);
        Screen = new ClockScreen(new ClockViewModel(new ClockParts(
            time,
            new AlarmEngine(time, new JsonAlarmStore(Path.Combine(files.Data, "alarmas.json"))),
            _hardware,
            new WeatherService(time, new OpenMeteo(OpenMeteo.CreateClient(), time), new FileCityStore(Path.Combine(files.Data, "ciudad.txt"))),
            _radio,
            _preferences,
            _updater)));
        _hardware.Start();
    }

    public ClockScreen Screen { get; }

    public void Dispose()
    {
        _preferences.SaveNow();
        _updater.Dispose();
        _hardware.Dispose();
        _radio.Dispose();
        _alarm.Dispose();
    }

    private static void Post(Action action) => Dispatcher.UIThread.Post(action);
}
