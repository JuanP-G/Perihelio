namespace Perihelio.Core.Hardware;

/// <summary>Decide el brillo y el modo noche según la luz de la habitación.</summary>
public sealed class RoomLight
{
    /// <summary>
    /// Dos límites distintos para entrar y salir: con uno solo, una luz justo en el límite haría parpadear
    /// la pantalla entre los dos modos.
    /// </summary>
    public const double DarkBelow = 3;
    public const double BrightAbove = 10;

    private const double FullBrightnessLux = 500;
    private const double MinimumBrightness = 0.06;

    public bool IsDark { get; private set; }

    public double Brightness { get; private set; } = 1;

    public void Update(double lux)
    {
        IsDark = IsDark ? lux <= BrightAbove : lux < DarkBelow;

        // El ojo percibe la luz de forma logarítmica: de 1 a 10 lux se nota tanto como de 10 a 100.
        var level = Math.Log10(1 + Math.Max(0, lux)) / Math.Log10(1 + FullBrightnessLux);
        Brightness = Math.Clamp(level, MinimumBrightness, 1);
    }
}
