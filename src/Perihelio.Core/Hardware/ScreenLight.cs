using Perihelio.Core.Settings;

namespace Perihelio.Core.Hardware;

/// <summary>Decide el brillo, con el sensor o sin él, y cuándo se pone la pantalla en rojo, que va por horas.</summary>
public sealed class ScreenLight(TimeProvider time, IClockHardware hardware, Preferences preferences)
{
    /// <summary>Con la barra al mínimo la pantalla se tiene que seguir viendo para poder subirla.</summary>
    private const double Dimmest = 0.02;

    /// <summary>
    /// Lo elegido con la barra en automático vale tal cual mientras la habitación no cambie esto. Después solo queda la preferencia,
    /// y con un tope: si no, subirla una vez a tope era quedarse a tope para siempre.
    /// </summary>
    private const double AnotherLight = 0.12;

    /// <summary>Lo más que sigue siendo de noche con la habitación a oscuras, desde que puede acabar.</summary>
    private static readonly TimeSpan LongestMorning = TimeSpan.FromHours(5);

    private readonly RoomLight _room = new();
    private bool _isAwake;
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

        var byItself = (IsNightTime(), preferences.Current.RedAtNight);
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

    /// <summary>La luz solo acaba la noche a partir de su hora: encenderla a las tres para ir al baño no es levantarse.</summary>
    private bool IsNightTime()
    {
        var (now, from, until) = (TimeOnly.FromDateTime(time.GetLocalNow().DateTime), preferences.Current.NightFrom, preferences.Current.NightUntil);
        if (now.IsBetween(from, until))
        {
            _isAwake = false;
            return true;
        }

        _isAwake |= !HasSensor || _room.IsLit;
        return !_isAwake && from != until && now.IsBetween(until, until.Add(LongestMorning));
    }
}
