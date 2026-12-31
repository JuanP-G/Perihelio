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
            $"https://api.open-meteo.com/v1/forecast?latitude={city.Latitude}&longitude={city.Longitude}&current=temperature_2m,weather_code,is_day");
        var json = await http.GetByteArrayAsync(url, cancel).ConfigureAwait(false);
        return Parse(json, time.GetUtcNow());
    }

    public static WeatherReport Parse(ReadOnlySpan<byte> json, DateTimeOffset receivedAt)
    {
        var current = JsonSerializer.Deserialize(json, OpenMeteoJson.Default.OpenMeteoAnswer)?.Current
            ?? throw new JsonException("La respuesta no trae el tiempo actual.");
        return new WeatherReport(
            current.Temperature, WeatherReport.SkyFromCode(current.WeatherCode), current.IsDay == 1, receivedAt);
    }
}

internal sealed record OpenMeteoAnswer([property: JsonPropertyName("current")] OpenMeteoCurrent? Current);

internal sealed record OpenMeteoCurrent(
    [property: JsonPropertyName("temperature_2m"), JsonRequired] double Temperature,
    [property: JsonPropertyName("weather_code"), JsonRequired] int WeatherCode,
    [property: JsonPropertyName("is_day"), JsonRequired] int IsDay);

[JsonSerializable(typeof(OpenMeteoAnswer))]
internal sealed partial class OpenMeteoJson : JsonSerializerContext;
