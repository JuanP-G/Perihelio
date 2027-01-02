namespace Perihelio.Core.Hardware;

/// <summary>Traduce lo que mide el sensor a brillo y a si la habitación está a oscuras, sin sobresaltos.</summary>
/// <remarks>
/// El sensor de este reloj no da lux, sino números enteros muy pequeños. Medidos en él: 1 o 2 tapado, de 5 a 10 a lo largo de una
/// tarde en la misma habitación, 12 o 13 con la lámpara encendida y 26 con mucha luz. Entre 5 y 13 está casi todo, así que ahí es
/// donde más tiene que cambiar el brillo.
/// </remarks>
public sealed class RoomLight
{
    /// <summary>Hasta aquí está a oscuras. El siguiente número ya es luz: una habitación normal no pasa de 5.</summary>
    public const double Dark = 2.5;

    /// <summary>Una mano que va a tocar la pantalla tapa el sensor, y eso no es de noche.</summary>
    public static readonly TimeSpan DarkAfter = TimeSpan.FromSeconds(5);

    /// <summary>Desde aquí, todo el brillo.</summary>
    private const double Bright = 20;

    /// <summary>El brillo con la menor luz que aún no es estar a oscuras.</summary>
    private const double Least = 0.1;

    /// <summary>Una diferencia así es que ha cambiado la luz; menos puede ser que el sensor baile.</summary>
    private const double Noticeable = 0.12;

    /// <summary>
    /// Cuántos segundos tarda en recorrer dos tercios del camino. Lo que no llega a notarse también se sigue, pero tan despacio que
    /// el baile no se ve: dejarlo sin seguir era quedarse clavado con la luz de una tarde entera.
    /// </summary>
    private const double Pace = 1.5;
    private const double SlowPace = 10;

    private TimeSpan? _updatedAt;
    private TimeSpan? _darkSince;

    public bool IsDark { get; private set; }

    /// <summary>El brillo que pide la luz que hay, de 0 a 1.</summary>
    public double Brightness { get; private set; } = 1;

    /// <param name="now">El tiempo que lleva en marcha, desde donde sea.</param>
    public void Update(double light, TimeSpan now)
    {
        // El ojo percibe la luz de forma logarítmica: de 1 a 10 se nota tanto como de 10 a 100.
        var wanted = Math.Clamp(Least + ((1 - Least) * Math.Log(Math.Max(Dark, light) / Dark) / Math.Log(Bright / Dark)), Least, 1);
        if (_updatedAt is not { } before)
        {
            (IsDark, Brightness) = (light < Dark, wanted);
        }
        else
        {
            Follow(wanted, now - before);
        }

        _updatedAt = now;
        _darkSince = light < Dark ? _darkSince ?? now : null;
        IsDark = _darkSince is { } since && (IsDark || now - since >= DarkAfter);
    }

    private void Follow(double wanted, TimeSpan elapsed)
    {
        var distance = wanted - Brightness;
        var pace = Math.Abs(distance) > Noticeable ? Pace : SlowPace;
        Brightness += distance * (1 - Math.Exp(-elapsed.TotalSeconds / pace));
    }
}
