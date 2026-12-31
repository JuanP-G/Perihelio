namespace Perihelio.Core.Weather;

public enum Sky
{
    Clear,
    PartlyCloudy,
    Cloudy,
    Fog,
    Drizzle,
    Rain,
    Snow,
    Storm,
}

/// <param name="IsDay">Si el sol está fuera en esa ciudad.</param>
/// <param name="ReceivedAt">Cuándo se consiguió, para no enseñar un dato viejo como si fuera de ahora.</param>
public sealed record WeatherReport(double Temperature, Sky Sky, bool IsDay, DateTimeOffset ReceivedAt)
{
    /// <summary>Convierte el código de la Organización Meteorológica Mundial (tabla WMO 4677, como la usa Open-Meteo).</summary>
    public static Sky SkyFromCode(int code) => code switch
    {
        0 or 1 => Sky.Clear,
        2 => Sky.PartlyCloudy,
        3 => Sky.Cloudy,
        45 or 48 => Sky.Fog,
        >= 51 and <= 57 => Sky.Drizzle,
        (>= 61 and <= 67) or (>= 80 and <= 82) => Sky.Rain,
        (>= 71 and <= 77) or 85 or 86 => Sky.Snow,
        >= 95 => Sky.Storm,
        _ => Sky.Cloudy,
    };
}
