using Perihelio.Core.Settings;

namespace Perihelio.Core.Hardware;

/// <summary>Decide el brillo y cuándo se pone la pantalla en rojo, con el sensor o sin él.</summary>
public sealed class ScreenLight(TimeProvider time, IClockHardware hardware, Preferences preferences)
{
    /// <summary>Sin sensor, la noche va por horario.</summary>
    public static readonly TimeOnly NightStarts = new(23, 0);
    public static readonly TimeOnly NightEnds = new(7, 0);

    /// <summary>Con la barra al mínimo la pantalla se tiene que seguir viendo para poder subirla.</summary>
    private const double Dimmest = 0.02;

    /// <summary>
    /// Lo elegido con la barra en automático vale tal cual mientras la habitación no cambie esto. Después solo queda la preferencia,
    /// y con un tope: si no, subirla una vez a tope era quedarse a tope para siempre.
    /// </summary>
    private const double AnotherLight = 0.12;

    private readonly RoomLight _room = new();
    private (double Level, double Room)? _held;
    private (bool IsNight, bool RedAtNight) _byItself;
    private bool? _chosen;

    public bool HasSensor => hardware.Light is not null;

    public bool IsAutomatic => HasSensor && preferences.Current.AutoBrightness;

    /// <summary>Si toca la pantalla en rojo.</summary>
    public bool IsNight => _chosen ?? (_byItself.IsNight && _byItself.RedAtNight);

    public double Brightness { get; private set; } = 1;

    /// <summary>Lo más que se puede subir ahora mismo.</summary>
    public double Maximum => IsNightLevel ? preferences.Current.NightMaximum : 1;

    /// <summary>Aunque no se quiera el rojo, de noche vale el brillo de noche.</summary>
    private bool IsNightLevel => _chosen ?? _byItself.IsNight;

    public void Tick()
    {
        if (hardware.Light is { } light)
        {
            _room.Update(light, time.GetElapsedTime(0));
        }

        if (_held is { } held && Math.Abs(_room.Brightness - held.Room) > AnotherLight)
        {
            _held = null;
        }

        var byItself = (HasSensor ? _room.IsDark : IsNightTime(), preferences.Current.RedAtNight);
        if (byItself != _byItself)
        {
            // Lo elegido a mano dura hasta que la noche o el día llegan por sí solos.
            _byItself = byItself;
            _chosen = null;
        }

        // De noche todas las habitaciones son iguales: vale siempre el brillo de noche.
        var wanted = IsNightLevel ? preferences.Current.NightBrightness
            : IsAutomatic ? _held?.Level ?? _room.Brightness + preferences.Current.BrightnessShift
            : preferences.Current.Brightness;
        Brightness = Math.Clamp(wanted, Dimmest, Maximum);
    }

    public void ToggleNight() => _chosen = !IsNight;

    /// <summary>En automático, elegir un brillo es decir «con esta luz lo quiero así»: lo afina, no lo quita.</summary>
    public void SetBrightness(double level)
    {
        if (IsAutomatic && !IsNightLevel)
        {
            _held = (level, _room.Brightness);
        }

        preferences.Change(settings => IsNightLevel ? settings with { NightBrightness = level }
            : IsAutomatic ? settings with { BrightnessShift = Math.Clamp(level - _room.Brightness, -ClockSettings.LargestShift, ClockSettings.LargestShift) }
            : settings with { Brightness = level });
    }

    public void SetAutomatic(bool isAutomatic)
    {
        _held = null;
        if (isAutomatic)
        {
            // Volver a encenderlo es también la manera de olvidar lo afinado.
            preferences.Change(settings => settings with { AutoBrightness = true, BrightnessShift = 0 });
        }
        else if (IsAutomatic)
        {
            // Se queda como estaba, para que la pantalla no dé un salto.
            preferences.Change(settings => settings with { AutoBrightness = false });
            SetBrightness(Brightness);
        }
    }

    private bool IsNightTime() => TimeOnly.FromDateTime(time.GetLocalNow().DateTime).IsBetween(NightStarts, NightEnds);
}
