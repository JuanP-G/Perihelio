using Avalonia.Media;
using Perihelio.Core.Weather;

namespace Perihelio.UI;

/// <summary>
/// Colores de la pantalla según el tiempo que hace. <see cref="Top"/> y <see cref="Bottom"/> son el cielo de
/// la pantalla principal. Las demás páginas van sobre <see cref="Surface"/> y <see cref="Card"/>, que son ese
/// mismo cielo casi a oscuras: todo el reloj cambia de tono a la vez.
/// </summary>
/// <param name="Soft">Texto secundario sobre el cielo.</param>
/// <param name="Muted">Texto secundario en las demás páginas.</param>
/// <param name="Accent">Lo que está encendido o elegido.</param>
/// <param name="Heart">El corazón de las favoritas.</param>
/// <param name="Sun">El sol del logo.</param>
public sealed record Palette(
    string Name, Color Top, Color Bottom, Color Surface, Color Card, Color Ink, Color Soft, Color Muted, Color Line, Color Accent, Color Heart, Color Sun)
{
    /// <summary>Habitación a oscuras: negro y rojo tenue, que es lo que menos molesta para volver a dormirse.</summary>
    public static readonly Palette Dark = new(
        "A oscuras", Colors.Black, Colors.Black,
        Surface: Colors.Black, Card: Color.Parse("#1C0906"),
        Ink: Color.Parse("#DB4731"), Soft: Color.Parse("#A8382A"), Muted: Color.Parse("#C4442F"),
        Line: Color.Parse("#3A120C"), Accent: Color.Parse("#DB4731"), Heart: Color.Parse("#DB4731"),
        Sun: Color.Parse("#DB4731"));

    /// <summary>Azul, solo con sol. La pantalla del reloj tira a azul, y un gris azulado parece un cielo despejado.</summary>
    private static readonly Dictionary<Sky, Palette> Days = new()
    {
        [Sky.Clear] = OnSky("Soleado", "#2A62C4", "#1784BE"),
        [Sky.PartlyCloudy] = OnSky("Parcialmente soleado", "#2C5CC0", "#137BB8"),
        [Sky.Cloudy] = OnSky("Nublado", "#54575B", "#6C7074"),
        [Sky.Fog] = OnSky("Niebla", "#605F5B", "#72716C"),
        [Sky.Drizzle] = OnSky("Llovizna", "#454E58", "#5D6872"),
        [Sky.Rain] = OnSky("Lluvia", "#343D48", "#4A5663"),
        [Sky.Snow] = OnSky("Nieve", "#5C656E", "#747E88"),
        [Sky.Storm] = OnSky("Tormenta", "#22252D", "#393E49"),
    };

    private static readonly Dictionary<Sky, Palette> Nights = Days.ToDictionary(
        day => day.Key,
        day => OnSky(
            day.Value.Name + ", de noche",
            Mix(day.Value.Top, Color.Parse("#050A18"), 0.72),
            Mix(day.Value.Bottom, Color.Parse("#0A1226"), 0.6),
            tint: day.Value));

    public static IEnumerable<Palette> All => [.. Days.Values, .. Nights.Values, Dark];

    public static Palette For(Sky sky, bool isDay) => (isDay ? Days : Nights)[sky];

    private static Palette OnSky(string name, string top, string bottom) =>
        OnSky(name, Color.Parse(top), Color.Parse(bottom), tint: null);

    /// <param name="tint">De noche, los colores de las páginas siguen saliendo del cielo de día.</param>
    private static Palette OnSky(string name, Color top, Color bottom, Palette? tint)
    {
        var night = Color.Parse("#070B14");
        return new Palette(
            name, top, bottom,
            Surface: tint?.Surface ?? Mix(top, night, 0.84),
            Card: tint?.Card ?? Mix(top, night, 0.68),
            Ink: Colors.White, Soft: Color.Parse("#E3E9EE"), Muted: Color.Parse("#A9B7CB"),
            Line: Color.Parse("#26FFFFFF"),
            Accent: tint?.Accent ?? Mix(bottom, Colors.White, 0.62),
            Heart: Color.Parse("#FF4F5E"), Sun: Color.Parse("#FFC652"));
    }

    private static Color Mix(Color a, Color b, double amount)
    {
        return Color.FromRgb(Channel(a.R, b.R), Channel(a.G, b.G), Channel(a.B, b.B));

        byte Channel(byte from, byte to) => (byte)Math.Round(from + ((to - from) * amount));
    }
}

/// <summary>Lo que dibuja el fondo. Sin <paramref name="Sky"/> es un cielo liso, porque no se sabe qué tiempo hace.</summary>
public sealed record Scene(Sky? Sky, bool IsDay, Palette Palette)
{
    public static Scene For(WeatherReport? report, TimeOnly time, bool darkRoom)
    {
        var isDay = report?.IsDay ?? time.Hour is >= 8 and < 20;
        return darkRoom
            ? new Scene(null, isDay, Palette.Dark)
            : new Scene(report?.Sky, isDay, Palette.For(report?.Sky ?? Core.Weather.Sky.Clear, isDay));
    }
}
