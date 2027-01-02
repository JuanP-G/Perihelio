using System.Globalization;
using Perihelio.Core.Alarms;
using Perihelio.Core.Weather;

namespace Perihelio.UI;

/// <summary>Convierte horas, días y el tiempo en el texto que se ve en pantalla.</summary>
public static class Texts
{
    // Escritos aquí para no llevar los idiomas de todo el mundo, que en Linux ocupan más que el reloj entero.
    private static readonly string[] WeekDayNames =
        ["Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado"];

    private static readonly string[] MonthNames =
    [
        "enero", "febrero", "marzo", "abril", "mayo", "junio",
        "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre",
    ];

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

    public static string WeekDay(DateTimeOffset date) => WeekDay(date.DayOfWeek);

    public static string WeekDay(DayOfWeek day) => WeekDayNames[(int)day];

    public static string Date(DateTimeOffset date) => $"{date.Day} de {MonthNames[date.Month - 1]}";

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
