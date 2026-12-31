namespace Perihelio.Core.Alarms;

/// <summary>Calcula cuándo suena una alarma. Sin estado: solo depende de lo que recibe.</summary>
public static class AlarmSchedule
{
    /// <summary>La primera vez que suena estrictamente después de <paramref name="after"/>, o null si está apagada.</summary>
    public static DateTimeOffset? Next(Alarm alarm, DateTimeOffset after, TimeZoneInfo zone)
    {
        if (!alarm.Enabled)
        {
            return null;
        }

        var firstDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, zone).DateTime);

        // Hasta 7 días después: una alarma semanal cuya hora de hoy ya ha pasado suena dentro de una semana.
        for (var offset = 0; offset <= 7; offset++)
        {
            var day = firstDay.AddDays(offset);
            if (!alarm.IsOneShot && !alarm.Days.HasFlag(day.DayOfWeek.ToWeekDays()))
            {
                continue;
            }

            var candidate = ToInstant(day.ToDateTime(alarm.Time), zone);
            if (candidate > after)
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>La próxima de todas las alarmas, o null si no hay ninguna encendida.</summary>
    public static DateTimeOffset? Next(IEnumerable<Alarm> alarms, DateTimeOffset after, TimeZoneInfo zone) =>
        alarms.Select(alarm => Next(alarm, after, zone)).Min();

    /// <summary>
    /// Convierte una hora local en un instante. En el cambio de hora de primavera hay una hora que no existe:
    /// la alarma suena igual, una hora más tarde en el reloj. En el de otoño hay una que se repite: suena
    /// solo la primera vez.
    /// </summary>
    private static DateTimeOffset ToInstant(DateTime local, TimeZoneInfo zone)
    {
        if (zone.IsInvalidTime(local))
        {
            var offsetBefore = zone.GetUtcOffset(local.AddHours(-3));
            return TimeZoneInfo.ConvertTime(new DateTimeOffset(local, offsetBefore), zone);
        }

        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }
}
