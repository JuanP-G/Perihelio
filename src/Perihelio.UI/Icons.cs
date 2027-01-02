using Avalonia.Media;
using Perihelio.Core.Weather;

namespace Perihelio.UI;

/// <summary>Iconos de línea, dibujados sobre 32×32.</summary>
public static class Icons
{
    private const string Cloud = "M10,25 A6,6 0 0 1 9.5,13 A8,8 0 0 1 25,14.5 A5.3,5.3 0 0 1 24.5,25 Z";
    private const string HighCloud = "M10,20 A5.5,5.5 0 0 1 9.5,9 A7.5,7.5 0 0 1 24.5,10.5 A4.8,4.8 0 0 1 24,20 Z";

    public static readonly Geometry AlarmClock = Geometry.Parse(
        "M16,7 A10,10 0 1 1 15.99,7 Z M16,12 V17 L19.5,20 M4,8.5 L8.5,4.5 M28,8.5 L23.5,4.5");
    public static readonly Geometry Back = Geometry.Parse("M19,8 L11,16 L19,24");
    public static readonly Geometry Next = Geometry.Parse("M13,9 L20,16 L13,23");
    public static readonly Geometry Radio = Geometry.Parse(
        "M7.5,11.5 H24.5 A3.5,3.5 0 0 1 28,15 V23 A3.5,3.5 0 0 1 24.5,26.5 H7.5 A3.5,3.5 0 0 1 4,23 V15 A3.5,3.5 0 0 1 7.5,11.5 Z "
        + "M9,11.5 L22.5,5 M11.5,15.8 A3.2,3.2 0 1 1 11.49,15.8 Z M19,17 H23.5 M19,21 H23.5");
    public static readonly Geometry Gear = Geometry.Parse(
        "M13.8,6.6 L14.3,3.5 L17.7,3.5 L18.2,6.6 A9.6,9.6 0 0 1 21.1,7.9 L23.6,6.0 L26.0,8.4 L24.1,10.9 "
        + "A9.6,9.6 0 0 1 25.4,13.8 L28.5,14.3 L28.5,17.7 L25.4,18.2 A9.6,9.6 0 0 1 24.1,21.1 L26.0,23.6 "
        + "L23.6,26.0 L21.1,24.1 A9.6,9.6 0 0 1 18.2,25.4 L17.7,28.5 L14.3,28.5 L13.8,25.4 A9.6,9.6 0 0 1 "
        + "10.9,24.1 L8.4,26.0 L6.0,23.6 L7.9,21.1 A9.6,9.6 0 0 1 6.6,18.2 L3.5,17.7 L3.5,14.3 L6.6,13.8 "
        + "A9.6,9.6 0 0 1 7.9,10.9 L6.0,8.4 L8.4,6.0 L10.9,7.9 A9.6,9.6 0 0 1 13.8,6.6 Z M16,12 A4,4 0 1 1 "
        + "15.99,12 Z");
    public static readonly Geometry Brightness = Geometry.Parse(
        "M16,11 A5,5 0 1 1 15.99,11 Z M16,4.5 V6 M16,26 V27.5 M4.5,16 H6 M26,16 H27.5 M7.9,7.9 L9,9 M23,23 L24.1,24.1 M7.9,24.1 L9,23 M23,9 L24.1,7.9");
    public static readonly Geometry Speaker = Geometry.Parse(
        "M5.5,12.5 H9.5 L16,7.5 V24.5 L9.5,19.5 H5.5 A1,1 0 0 1 4.5,18.5 V13.5 A1,1 0 0 1 5.5,12.5 Z "
        + "M20.5,12.3 A5.2,5.2 0 0 1 20.5,19.7 M24,8.6 A10.4,10.4 0 0 1 24,23.4");
    public static readonly Geometry Power = Geometry.Parse("M16,5 V15 M10.2,8.2 A10,10 0 1 0 21.8,8.2");
    public static readonly Geometry Timer = Geometry.Parse("M16,6 A10,10 0 1 1 15.99,6 Z M16,10.5 V16 L20,18.5");
    public static readonly Geometry Search = Geometry.Parse("M14,6 A8,8 0 1 1 13.99,6 Z M20,20 L26,26");
    public static readonly Geometry Erase = Geometry.Parse(
        "M11,8 H27 V24 H11 L4.5,16 Z M15.5,12.5 L22.5,19.5 M22.5,12.5 L15.5,19.5");
    public static readonly Geometry Heart = Geometry.Parse(
        "M16,26 C8,20.5 5,16.5 5,12.3 A5.6,5.6 0 0 1 16,10.4 A5.6,5.6 0 0 1 27,12.3 C27,16.5 24,20.5 16,26 Z");
    public static readonly Geometry Sound = Geometry.Parse("M8,13 V19 M13.3,8 V24 M18.7,11 V21 M24,14 V18");
    public static readonly Geometry Shift = Geometry.Parse("M16,6 L26,16.5 H20.5 V25 H11.5 V16.5 H6 Z");
    public static readonly Geometry ShiftLock = Geometry.Parse("M16,4 L26,14.5 H20.5 V21 H11.5 V14.5 H6 Z M11.5,26 H20.5");
    public static readonly Geometry Wifi = Geometry.Parse(
        "M5,13 A15.5,15.5 0 0 1 27,13 M9,17.5 A9.8,9.8 0 0 1 23,17.5 M12.8,21.8 A4.5,4.5 0 0 1 19.2,21.8 M16,25.4 H16.1");
    public static readonly Geometry Pin = Geometry.Parse(
        "M16,28 C10,21 7.5,17 7.5,13 A8.5,8.5 0 0 1 24.5,13 C24.5,17 22,21 16,28 Z M16,10.2 A2.8,2.8 0 1 1 15.99,10.2 Z");
    public static readonly Geometry Update = Geometry.Parse("M16,5 V19 M10,13.5 L16,19.5 L22,13.5 M6,25.5 H26");
    public static readonly Geometry Info = Geometry.Parse("M16,5.5 A10.5,10.5 0 1 1 15.99,5.5 Z M16,15 V21.5 M16,10.8 H16.1");

    private static readonly Geometry Sun = Geometry.Parse(
        "M16,10 A6,6 0 1 1 15.99,10 Z M16,3 V5 M16,27 V29 M3,16 H5 M27,16 H29 "
        + "M6.8,6.8 L8.2,8.2 M23.8,23.8 L25.2,25.2 M6.8,25.2 L8.2,23.8 M23.8,8.2 L25.2,6.8");

    public static readonly Geometry Moon = Geometry.Parse("M26,19.5 A11,11 0 1 1 13,5.5 A9,9 0 0 0 26,19.5 Z");

    private static readonly Geometry SunBehindCloud = Geometry.Parse(
        "M5,29 A5.3,5.3 0 0 1 13,23.6 A8,8 0 0 1 28,29 Z M10.3,18.6 A8.5,8.5 0 1 1 22.6,16.6");

    private static readonly Geometry MoonBehindCloud = Geometry.Parse(
        "M5,29 A5.3,5.3 0 0 1 13,23.6 A8,8 0 0 1 28,29 Z M10.3,18.6 A8.5,8.5 0 0 1 15.5,3 A8,8 0 0 0 24.5,13.2 A8.5,8.5 0 0 1 22.6,16.6");

    private static readonly Dictionary<Sky, Geometry> Others = new()
    {
        [Sky.Cloudy] = Geometry.Parse(Cloud),
        [Sky.Fog] = Geometry.Parse("M7,9 H25 M4,14 H22 M9,19 H28 M6,24 H23"),
        [Sky.Drizzle] = Geometry.Parse(HighCloud + " M12.5,24 L12,26 M20,24 L19.5,26"),
        [Sky.Rain] = Geometry.Parse(HighCloud + " M11.5,24 L10.5,28 M17,24 L16,28 M22.5,24 L21.5,28"),
        [Sky.Snow] = Geometry.Parse(HighCloud + " M11,25 H11.1 M17,25 H17.1 M23,25 H23.1 M14,29 H14.1 M20,29 H20.1"),
        [Sky.Storm] = Geometry.Parse(HighCloud + " M17.5,17 L13.5,23.5 H18 L15,30"),
    };

    public static Geometry For(Sky sky, bool isDay) => sky switch
    {
        Sky.Clear => isDay ? Sun : Moon,
        Sky.PartlyCloudy => isDay ? SunBehindCloud : MoonBehindCloud,
        _ => Others[sky],
    };
}
