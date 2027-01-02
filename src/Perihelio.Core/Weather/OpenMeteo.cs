using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Perihelio.Core.Weather;

public interface IWeatherSource
{
    Task<WeatherReport> GetAsync(City city, CancellationToken cancel);
}

/// <summary>
/// El tiempo de open-meteo.com: gratis para uso personal y sin cuenta ni clave. Solo recibe las coordenadas
/// del centro de la ciudad elegida.
/// </summary>
public sealed class OpenMeteo(HttpClient http, TimeProvider time) : IWeatherSource
{
    /// <summary>Las que se enseñan y alguna más, por si tarda en poder preguntar otra vez.</summary>
    private const int Hours = 20;

    private const int MaxResponseBytes = 64 * 1024;

    public static HttpClient CreateClient() => new()
    {
        Timeout = TimeSpan.FromSeconds(20),
        MaxResponseContentBufferSize = MaxResponseBytes,
    };

    public async Task<WeatherReport> GetAsync(City city, CancellationToken cancel)
    {
        var url = string.Create(
            CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={city.Latitude}&longitude={city.Longitude}&timezone=auto"
            + $"&current=temperature_2m,weather_code,is_day"
            + $"&forecast_hours={Hours}&hourly=temperature_2m,weather_code,is_day,precipitation_probability"
            + $"&forecast_days=7&daily=temperature_2m_min,temperature_2m_max,weather_code,precipitation_probability_max");
        var json = await http.GetByteArrayAsync(url, cancel).ConfigureAwait(false);
        return Parse(json, time.GetUtcNow());
    }

    public static WeatherReport Parse(ReadOnlySpan<byte> json, DateTimeOffset receivedAt)
    {
        var answer = JsonSerializer.Deserialize(json, OpenMeteoJson.Default.OpenMeteoAnswer);
        var current = answer?.Current ?? throw new JsonException("La respuesta no trae el tiempo actual.");
        return new WeatherReport(
            current.Temperature, WeatherReport.SkyFromCode(current.WeatherCode), current.IsDay == 1, receivedAt)
        {
            Forecast = ReadForecast(answer),
        };
    }

    /// <summary>Viene en columnas. Un hueco en ellas quita esa hora o ese día, no todo lo demás.</summary>
    private static Forecast? ReadForecast(OpenMeteoAnswer answer)
    {
        if (answer.Hourly is not { } hourly || answer.Daily is not { } daily)
        {
            return null;
        }

        var offset = TimeSpan.FromSeconds(answer.Offset);
        var hours = new List<HourForecast>();
        for (var i = 0; i < hourly.Time.Length; i++)
        {
            if (At(hourly.Temperature, i) is { } temperature && At(hourly.WeatherCode, i) is { } code)
            {
                hours.Add(new HourForecast(
                    new DateTimeOffset(hourly.Time[i], offset), temperature, WeatherReport.SkyFromCode((int)code),
                    At(hourly.IsDay, i) != 0, (int)(At(hourly.Rain, i) ?? 0)));
            }
        }

        var days = new List<DayForecast>();
        for (var i = 0; i < daily.Time.Length; i++)
        {
            if (At(daily.Lowest, i) is { } lowest && At(daily.Highest, i) is { } highest && At(daily.WeatherCode, i) is { } code)
            {
                days.Add(new DayForecast(
                    daily.Time[i], lowest, highest, WeatherReport.SkyFromCode((int)code), (int)(At(daily.Rain, i) ?? 0)));
            }
        }

        return new Forecast(offset, hours, days);

        static double? At(double?[]? column, int index) => index < column?.Length ? column[index] : null;
    }
}

internal sealed record OpenMeteoAnswer(
    [property: JsonPropertyName("current")] OpenMeteoCurrent? Current,
    [property: JsonPropertyName("utc_offset_seconds")] int Offset,
    [property: JsonPropertyName("hourly")] OpenMeteoHours? Hourly,
    [property: JsonPropertyName("daily")] OpenMeteoDays? Daily);

internal sealed record OpenMeteoHours(
    [property: JsonPropertyName("time"), JsonRequired] DateTime[] Time,
    [property: JsonPropertyName("temperature_2m")] double?[]? Temperature,
    [property: JsonPropertyName("weather_code")] double?[]? WeatherCode,
    [property: JsonPropertyName("is_day")] double?[]? IsDay,
    [property: JsonPropertyName("precipitation_probability")] double?[]? Rain);

internal sealed record OpenMeteoDays(
    [property: JsonPropertyName("time"), JsonRequired] DateOnly[] Time,
    [property: JsonPropertyName("temperature_2m_min")] double?[]? Lowest,
    [property: JsonPropertyName("temperature_2m_max")] double?[]? Highest,
    [property: JsonPropertyName("weather_code")] double?[]? WeatherCode,
    [property: JsonPropertyName("precipitation_probability_max")] double?[]? Rain);

internal sealed record OpenMeteoCurrent(
    [property: JsonPropertyName("temperature_2m"), JsonRequired] double Temperature,
    [property: JsonPropertyName("weather_code"), JsonRequired] int WeatherCode,
    [property: JsonPropertyName("is_day"), JsonRequired] int IsDay);

[JsonSerializable(typeof(OpenMeteoAnswer))]
internal sealed partial class OpenMeteoJson : JsonSerializerContext;
