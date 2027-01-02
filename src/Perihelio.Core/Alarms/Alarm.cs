namespace Perihelio.Core.Alarms;

/// <summary>Días en los que se repite una alarma. <see cref="None"/> significa que suena una sola vez.</summary>
[Flags]
public enum WeekDays
{
    None = 0,
    Monday = 1,
    Tuesday = 2,
    Wednesday = 4,
    Thursday = 8,
    Friday = 16,
    Saturday = 32,
    Sunday = 64,
    Weekdays = Monday | Tuesday | Wednesday | Thursday | Friday,
    Weekend = Saturday | Sunday,
    All = Weekdays | Weekend,
}

public sealed record Alarm(Guid Id, TimeOnly Time, WeekDays Days, bool Enabled)
{
    /// <summary>El nombre de su tono (<see cref="Audio.AlarmTone"/>). Sin él, o si ya no existe, suena el de siempre.</summary>
    public string? Tone { get; init; }

    /// <summary>La emisora con la que despierta, o null. Si no conecta suena el tono.</summary>
    public string? Station { get; init; }

    /// <summary>La última vez que se apagó, con la hora a la que tocaba: si se va la luz justo después, esa ya no vuelve a sonar.</summary>
    public DateTimeOffset? Stopped { get; init; }

    public bool IsOneShot => Days == WeekDays.None;
}

public static class WeekDaysExtensions
{
    public static WeekDays ToWeekDays(this DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => WeekDays.Monday,
        DayOfWeek.Tuesday => WeekDays.Tuesday,
        DayOfWeek.Wednesday => WeekDays.Wednesday,
        DayOfWeek.Thursday => WeekDays.Thursday,
        DayOfWeek.Friday => WeekDays.Friday,
        DayOfWeek.Saturday => WeekDays.Saturday,
        _ => WeekDays.Sunday,
    };
}
