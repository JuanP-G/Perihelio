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

    private readonly RoomLight _room = new();
    private (bool IsNight, bool RedAtNight) _byItself;
    private bool? _chosen;

    public bool HasSensor => hardware.Lux is not null;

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
        if (hardware.Lux is { } lux)
        {
            _room.Update(lux);
        }

        var byItself = (HasSensor ? _room.IsDark : IsNightTime(), preferences.Current.RedAtNight);
        if (byItself != _byItself)
        {
            // Lo elegido a mano dura hasta que la noche o el día llegan por sí solos.
            _byItself = byItself;
            _chosen = null;
        }

        var manual = IsNightLevel ? preferences.Current.NightBrightness : preferences.Current.Brightness;
        Brightness = Math.Min(Maximum, IsAutomatic ? _room.Brightness : Math.Max(Dimmest, manual));
    }

    public void ToggleNight() => _chosen = !IsNight;

    /// <summary>Elegir un brillo es decir «lo quiero así»: deja de ajustarse solo.</summary>
    public void SetBrightness(double level) => preferences.Change(settings => IsNightLevel
        ? settings with { NightBrightness = level, AutoBrightness = false }
        : settings with { Brightness = level, AutoBrightness = false });

    public void SetAutomatic(bool isAutomatic)
    {
        if (isAutomatic)
        {
            preferences.Change(settings => settings with { AutoBrightness = true });
        }
        else if (IsAutomatic)
        {
            // Se queda como estaba, para que la pantalla no dé un salto.
            SetBrightness(Brightness);
        }
    }

    private bool IsNightTime() => TimeOnly.FromDateTime(time.GetLocalNow().DateTime).IsBetween(NightStarts, NightEnds);
}
