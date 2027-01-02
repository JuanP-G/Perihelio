namespace Perihelio.Core.Hardware;

/// <summary>Traduce lo que mide el sensor a brillo, sin hacer caso de los cambios que no duran.</summary>
/// <remarks>
/// El sensor de este reloj no da lux, sino números enteros muy pequeños. Medidos en él: 1 o 2 tapado, de 5 a 10 a lo largo de una
/// tarde en la misma habitación, 12 o 13 con la lámpara encendida y 26 con mucha luz. Con poca luz, pasar de un número al siguiente
/// ya se nota, y el sensor baila entre dos: por eso no basta con ir despacio.
/// </remarks>
public sealed class RoomLight
{
    /// <summary>Lo que tiene que durar una luz para hacerle caso. Una mano, un coche que pasa o un relámpago no llegan.</summary>
    public static readonly TimeSpan Steady = TimeSpan.FromSeconds(4);

    /// <summary>Hasta aquí está a oscuras, y es el brillo mínimo. Una habitación normal no baja de 5.</summary>
    private const double Dark = 2.5;

    /// <summary>Desde aquí, todo el brillo.</summary>
    private const double Bright = 20;

    /// <summary>El brillo con la menor luz.</summary>
    private const double Least = 0.1;

    /// <summary>Cuántos segundos tarda en recorrer dos tercios del camino.</summary>
    private const double Pace = 1.5;

    private readonly Queue<(TimeSpan At, double Light)> _recent = new();
    private TimeSpan _updatedAt;
    private double _light;

    /// <summary>El brillo que pide la luz que hay, de 0 a 1.</summary>
    public double Brightness { get; private set; } = 1;

    /// <summary>Si hay luz, aunque sea poca.</summary>
    public bool IsLit => _light > Dark;

    /// <param name="now">El tiempo que lleva en marcha, desde donde sea.</param>
    public void Update(double light, TimeSpan now)
    {
        var isFirst = _recent.Count == 0;
        _recent.Enqueue((now, light));
        // Se queda también la última de antes, que es la luz que había al empezar el rato.
        while (_recent.Count > 1 && _recent.ElementAt(1).At <= now - Steady)
        {
            _recent.Dequeue();
        }

        // Solo se mueve si todo el rato ha habido más luz, o todo el rato menos, y hasta donde haya llegado siempre.
        _light = isFirst ? light : Math.Clamp(_light, _recent.Min(one => one.Light), _recent.Max(one => one.Light));
        var wanted = BrightnessFor(_light);
        Brightness = isFirst ? wanted : Brightness + ((wanted - Brightness) * (1 - Math.Exp(-(now - _updatedAt).TotalSeconds / Pace)));
        _updatedAt = now;
    }

    /// <summary>El ojo percibe la luz de forma logarítmica: de 1 a 10 se nota tanto como de 10 a 100.</summary>
    private static double BrightnessFor(double light) =>
        Math.Clamp(Least + ((1 - Least) * Math.Log(Math.Max(Dark, light) / Dark) / Math.Log(Bright / Dark)), Least, 1);
}
