using Perihelio.Core.Audio;
using Perihelio.Core.Hardware;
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
        _forced = sky is { } value ? new WeatherReport(12, value, isDay, DateTimeOffset.UtcNow) : null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Tick() => _real.Tick();

    public void Choose(City city) => _real.Choose(city);
}

/// <summary>El sensor, los botones, la pantalla y el altavoz del reloj, manejados desde el simulador.</summary>
public sealed class SimulatedHardware(AlarmSound? sound = null) : IClockHardware
{
    private double? _lux = 200;
    private bool _isTimeSynced = true;

    public event EventHandler? SensorsChanged;

    public event EventHandler<HardwareButton>? ButtonPressed;

    /// <summary>Ha cambiado el brillo o el sonido que pide la interfaz.</summary>
    public event EventHandler? OutputChanged;

    public string? WifiName => "Simulado";

    public double? Lux
    {
        get => _lux;
        set
        {
            _lux = value;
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

    public void Press(HardwareButton button) => ButtonPressed?.Invoke(this, button);

    public void SetBrightness(double level)
    {
        Brightness = level;
        OutputChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetAlarmSound(bool playing, double volume)
    {
        if (playing)
        {
            sound?.Start(volume);
        }
        else
        {
            sound?.Stop();
        }

        IsAlarmSoundOn = playing;
        AlarmVolume = volume;
        OutputChanged?.Invoke(this, EventArgs.Empty);
    }
}
