using Perihelio.Core.Audio;
using Perihelio.Core.Hardware;
using Perihelio.Core.Network;
using Perihelio.Core.Weather;

namespace Perihelio.Desktop;

/// <summary>La hora del PC, que se puede adelantar para probar alarmas sin esperar.</summary>
public sealed class SimulatedTime : TimeProvider
{
    public TimeSpan Offset { get; set; }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
}

/// <summary>El tiempo de verdad, o el que se elija en el simulador para ver cómo queda.</summary>
public sealed class SimulatedWeather : IWeather
{
    private readonly WeatherService _real;
    private WeatherReport? _forced;

    public SimulatedWeather(WeatherService real)
    {
        _real = real;
        _real.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Changed;

    public City? City => _real.City;

    public WeatherReport? Report => _forced ?? _real.Report;

    public void Force(Sky? sky, bool isDay)
    {
        _forced = sky is { } value ? new WeatherReport(12, value, isDay, DateTimeOffset.UtcNow) { Forecast = _real.Report?.Forecast } : null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Tick() => _real.Tick();

    public void Choose(City city) => _real.Choose(city);
}

/// <summary>Unas redes inventadas. Con cualquier contraseña conecta, menos con «incorrecta».</summary>
public sealed class SimulatedWifi(Action<Action, TimeSpan> later) : IWifi
{
    public event EventHandler? Changed;

    public WifiState State { get; private set; } = WifiState.Connected;

    public string? Name { get; private set; } = "Casa";

    public IReadOnlyList<WifiNetwork> Networks { get; private set; } = [];

    public bool IsSearching { get; private set; }

    public void Search()
    {
        IsSearching = true;
        Changed?.Invoke(this, EventArgs.Empty);
        later(() =>
        {
            IsSearching = false;
            Networks =
            [
                new("Casa", 3, WifiLock.Password), new("Vecinos del 3.º", 2, WifiLock.Password),
                new("Cafetería", 1, WifiLock.Open), new("Oficina", 0, WifiLock.Unsupported),
            ];
            Changed?.Invoke(this, EventArgs.Empty);
        }, TimeSpan.FromSeconds(2));
    }

    public void Connect(WifiNetwork network, string password)
    {
        Become(WifiState.Connecting, network.Name);
        later(() => Become(password == "incorrecta" ? WifiState.WrongPassword : WifiState.Connected, network.Name), TimeSpan.FromSeconds(3));
    }

    public void Forget() => Become(WifiState.Disconnected, null);

    private void Become(WifiState state, string? name)
    {
        (State, Name) = (state, name);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>El sensor, los botones, la pantalla y el altavoz del reloj, manejados desde el simulador.</summary>
public sealed class SimulatedHardware(AlarmSound? sound = null) : IClockHardware
{
    private double? _light = 15;
    private bool _isTimeSynced = true;

    public event EventHandler? SensorsChanged;

    public event EventHandler<HardwareButton>? ButtonPressed;

    /// <summary>Ha cambiado el brillo o el sonido que pide la interfaz.</summary>
    public event EventHandler? OutputChanged;

    public double? Light
    {
        get => _light;
        set
        {
            _light = value;
            SensorsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsTimeSynced
    {
        get => _isTimeSynced;
        set
        {
            _isTimeSynced = value;
            SensorsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public double Brightness { get; private set; } = 1;

    public bool IsAlarmSoundOn { get; private set; }

    public double AlarmVolume { get; private set; }

    public AlarmTone? Tone { get; private set; }

    public void Press(HardwareButton button) => ButtonPressed?.Invoke(this, button);

    public void SetBrightness(double level)
    {
        Brightness = level;
        OutputChanged?.Invoke(this, EventArgs.Empty);
    }

    public void StartAlarm(AlarmTone tone, double volume)
    {
        sound?.Start(tone, volume);
        (IsAlarmSoundOn, Tone, AlarmVolume) = (true, tone, volume);
        OutputChanged?.Invoke(this, EventArgs.Empty);
    }

    public void StopAlarm()
    {
        sound?.Stop();
        IsAlarmSoundOn = false;
        OutputChanged?.Invoke(this, EventArgs.Empty);
    }
}
