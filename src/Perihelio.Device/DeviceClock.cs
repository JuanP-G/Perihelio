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
    private readonly DeviceWifi _wifi;
    private readonly OnlineUpdater _updater;

    /// <param name="close">Cierra el programa; arranque.sh lo vuelve a abrir, ya con la versión nueva si la hay.</param>
    public DeviceClock(DeviceFiles files, DeviceInput input, Action close)
    {
        var time = new DeviceTime();
        var speaker = new AlsaSpeaker();
        _alarm = new AlarmSound(speaker);
        _radio = new RadioPlayer(new FfmpegDecoder(), speaker, Post);
        // Para saber cuánto tarda en sonar y por qué no lo hace.
        _radio.Changed += (_, _) => Console.WriteLine($"Radio: {_radio.State} {_radio.Problem}".TrimEnd());
        _preferences = new Preferences(time, new JsonSettingsStore(Path.Combine(files.Data, "ajustes.json")));
        // Sin esto, el registro no distingue un automático que falla de uno apagado.
        var brightness = "";
        _preferences.Changed += (_, _) =>
        {
            var now = FormattableString.Invariant($"Brillo: {(_preferences.Current.AutoBrightness ? "automático" : "a mano")}, ajuste {_preferences.Current.BrightnessShift:0.00}");
            if (now != brightness)
            {
                Console.WriteLine(brightness = now);
            }
        };
        _hardware = new DeviceHardware(files, input, _alarm, Post);
        _wifi = new DeviceWifi(new WpaControl(files.WifiControl, files.WifiAnswers).Ask, TimeProvider.System, Post);
        _updater = OnlineUpdater.Create(close);
        var update = _updater.State;
        _updater.Changed += (_, _) =>
        {
            // Mientras baja avisa de cada poco que llega.
            if (update != _updater.State)
            {
                update = _updater.State;
                Console.WriteLine($"Actualización: {update} {_updater.NewVersion} {(_updater.Problem == UpdateProblem.None ? "" : _updater.Problem)}".TrimEnd());
            }
        };
        Screen = new ClockScreen(new ClockViewModel(new ClockParts(
            time,
            new AlarmEngine(time, new JsonAlarmStore(Path.Combine(files.Data, "alarmas.json"))),
            _hardware,
            _wifi,
            new WeatherService(time, new OpenMeteo(OpenMeteo.CreateClient(), time), new FileCityStore(Path.Combine(files.Data, "ciudad.txt"))),
            _radio,
            _preferences,
            _updater)));
        _hardware.Start();
        _wifi.Start();
    }

    public ClockScreen Screen { get; }

    public void Dispose()
    {
        _preferences.SaveNow();
        _updater.Dispose();
        _hardware.Dispose();
        _wifi.Dispose();
        _radio.Dispose();
        _alarm.Dispose();
    }

    private static void Post(Action action) => Dispatcher.UIThread.Post(action);
}
