using System.Globalization;
using Perihelio.Core.Alarms;
using Perihelio.Core.Weather;

namespace Perihelio.UI;

/// <summary>Convierte horas, días y el tiempo en el texto que se ve en pantalla.</summary>
public static class Texts
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");

    public static readonly IReadOnlyList<(WeekDays Day, string Letter)> DayLetters =
    [
        (WeekDays.Monday, "L"),
        (WeekDays.Tuesday, "M"),
        (WeekDays.Wednesday, "X"),
        (WeekDays.Thursday, "J"),
        (WeekDays.Friday, "V"),
        (WeekDays.Saturday, "S"),
        (WeekDays.Sunday, "D"),
    ];

    public static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string WeekDay(DateTimeOffset date)
    {
        var name = date.ToString("dddd", Spanish);
        return char.ToUpper(name[0], Spanish) + name[1..];
    }

    public static string Date(DateTimeOffset date) => date.ToString("d 'de' MMMM", Spanish);

    /// <summary>La hora de la alarma, con el día delante si no es en las próximas 24 horas.</summary>
    public static string NextAlarm(DateTimeOffset alarm, DateTimeOffset now)
    {
        var time = Time(TimeOnly.FromDateTime(alarm.DateTime));
        if (alarm - now < TimeSpan.FromDays(1))
        {
            return time;
        }

        var day = DayLetters.First(letter => letter.Day == alarm.DayOfWeek.ToWeekDays()).Letter;
        return $"{day} {time}";
    }

    public static string Days(WeekDays days) => days switch
    {
        WeekDays.None => "Una vez",
        WeekDays.All => "Todos los días",
        WeekDays.Weekdays => "De lunes a viernes",
        WeekDays.Weekend => "Sábado y domingo",
        _ => string.Join("  ", DayLetters.Where(day => days.HasFlag(day.Day)).Select(day => day.Letter)),
    };

    /// <summary>Sin decimales y sin el «-0°» que saldría al redondear -0,3.</summary>
    public static string Degrees(double temperature) => $"{(int)Math.Round(temperature, MidpointRounding.AwayFromZero)}°";

    public static string SkyName(Sky sky, bool isDay) => sky switch
    {
        Sky.Clear => isDay ? "Soleado" : "Despejado",
        Sky.PartlyCloudy => isDay ? "Parcialmente soleado" : "Parcialmente nublado",
        Sky.Cloudy => "Nublado",
        Sky.Fog => "Niebla",
        Sky.Drizzle => "Llovizna",
        Sky.Rain => "Lluvia",
        Sky.Snow => "Nieve",
        _ => "Tormenta",
    };
}
