using Avalonia;

namespace Perihelio.Device;

/// <summary>Cuánto hay que girar el dibujo para que se vea derecho.</summary>
public enum Turn
{
    None,

    /// <summary>Un cuarto de vuelta a la derecha.</summary>
    Right,

    /// <summary>Media vuelta.</summary>
    Over,

    /// <summary>Un cuarto de vuelta a la izquierda, como está montada la pantalla del reloj.</summary>
    Left,
}

public static class ScreenTurn
{
    /// <summary>
    /// Se copia por cuadros de este lado. Al girar se salta de fila en cada punto, y así las filas que hacen falta
    /// caben en la memoria rápida del procesador.
    /// </summary>
    private const int Block = 16;

    /// <param name="width">Puntos por fila del dibujo.</param>
    /// <param name="stride">Puntos por fila de la pantalla, contando los que no se ven.</param>
    /// <param name="panel">Tamaño de la pantalla tal y como está montada.</param>
    public static void Copy(ReadOnlySpan<uint> drawing, int width, Span<uint> screen, int stride, PixelSize panel, Turn turn)
    {
        // Dónde empieza el dibujo visto desde la pantalla, y cuánto se avanza en él por cada fila y cada columna.
        var (first, perRow, perColumn) = turn switch
        {
            Turn.Right => ((panel.Width - 1) * width, 1, -width),
            Turn.Over => ((panel.Height * width) - 1, -width, -1),
            Turn.Left => (panel.Height - 1, -1, width),
            _ => (0, width, 1),
        };

        for (var top = 0; top < panel.Height; top += Block)
        {
            var bottom = Math.Min(top + Block, panel.Height);
            for (var left = 0; left < panel.Width; left += Block)
            {
                var right = Math.Min(left + Block, panel.Width);
                for (var row = top; row < bottom; row++)
                {
                    var from = first + (row * perRow) + (left * perColumn);
                    foreach (ref var pixel in screen[((row * stride) + left)..((row * stride) + right)])
                    {
                        pixel = drawing[from];
                        from += perColumn;
                    }
                }
            }
        }
    }
}
