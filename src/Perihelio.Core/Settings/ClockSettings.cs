using System.Text.Json;
using System.Text.Json.Serialization;

namespace Perihelio.Core.Settings;

/// <summary>Todo lo que el usuario puede ajustar, menos las alarmas y la ciudad. Los niveles van de 0 a 1.</summary>
public sealed record ClockSettings
{
    /// <summary>La alarma nunca baja de aquí: un despertador en silencio no sirve.</summary>
    public const double MinimumAlarmVolume = 0.2;

    /// <summary>Con más, el automático se quedaría a tope o al mínimo con cualquier luz.</summary>
    public const double LargestShift = 0.25;

    /// <summary>Entre qué se puede elegir <see cref="NightMaximum"/>.</summary>
    public const double LowestNightMaximum = 0.05;
    public const double HighestNightMaximum = 0.5;

    /// <summary>El puesto a mano de día.</summary>
    public double Brightness { get; init; } = 0.8;

    /// <summary>El puesto a mano de noche. Va aparte para no tener que bajarlo cada noche y subirlo cada mañana.</summary>
    public double NightBrightness { get; init; } = 0.15;

    /// <summary>De noche la pantalla nunca pasa de aquí, ni sola ni a mano.</summary>
    public double NightMaximum { get; init; } = 0.2;

    public bool AutoBrightness { get; init; } = true;

    /// <summary>Cuánto más o menos brillo que el automático se quiere, hasta <see cref="LargestShift"/>.</summary>
    public double BrightnessShift { get; init; }

    public bool RedAtNight { get; init; } = true;

    /// <summary>De qué hora a qué hora es de noche; si son la misma, nunca. Acaba desde la segunda, en cuanto haya luz.</summary>
    public TimeOnly NightFrom { get; init; } = new(23, 0);
    public TimeOnly NightUntil { get; init; } = new(7, 0);

    public double Volume { get; init; } = 0.4;

    public double AlarmVolume { get; init; } = 0.7;

    public IReadOnlyList<string> Favorites { get; init; } = [];

    public string? LastStation { get; init; }

    public bool AutoUpdate { get; init; } = true;

    /// <summary>Un archivo tocado a mano no puede dejar la pantalla negra ni la alarma muda.</summary>
    internal ClockSettings Checked() => this with
    {
        Brightness = Math.Clamp(Brightness, 0, 1),
        NightBrightness = Math.Clamp(NightBrightness, 0, 1),
        BrightnessShift = Math.Clamp(BrightnessShift, -LargestShift, LargestShift),
        NightMaximum = Math.Clamp(NightMaximum, LowestNightMaximum, HighestNightMaximum),
        Volume = Math.Clamp(Volume, 0, 1),
        AlarmVolume = Math.Clamp(AlarmVolume, MinimumAlarmVolume, 1),
        Favorites = Favorites ?? [],
    };
}

public interface ISettingsStore
{
    ClockSettings Load();

    void Save(ClockSettings settings);
}

public sealed class JsonSettingsStore(string path) : ISettingsStore
{
    public ClockSettings Load()
    {
        if (!File.Exists(path))
        {
            return new ClockSettings();
        }

        try
        {
            using var stream = File.OpenRead(path);
            return (JsonSerializer.Deserialize(stream, SettingsJson.Default.ClockSettings) ?? new ClockSettings()).Checked();
        }
        catch (JsonException)
        {
            File.Move(path, path + ".roto", overwrite: true);
            return new ClockSettings();
        }
    }

    public void Save(ClockSettings settings) =>
        SafeFile.Write(path, stream => JsonSerializer.Serialize(stream, settings, SettingsJson.Default.ClockSettings));
}

/// <summary>
/// Los ajustes en uso. Al arrastrar una barra cambian muchas veces por segundo, así que se guardan cuando
/// llevan un momento quietos: la memoria del reloj se gasta con cada escritura.
/// </summary>
public sealed class Preferences(TimeProvider time, ISettingsStore store)
{
    private static readonly TimeSpan SaveAfter = TimeSpan.FromSeconds(2);

    private long? _changedAt;

    public event EventHandler? Changed;

    public ClockSettings Current { get; private set; } = store.Load();

    public void Change(Func<ClockSettings, ClockSettings> change)
    {
        var next = change(Current);
        if (next == Current)
        {
            return;
        }

        Current = next;
        _changedAt = time.GetTimestamp();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Tick()
    {
        if (_changedAt is { } changedAt && time.GetElapsedTime(changedAt) >= SaveAfter)
        {
            SaveNow();
        }
    }

    public void SaveNow()
    {
        if (_changedAt is not null)
        {
            _changedAt = null;
            store.Save(Current);
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(ClockSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
