using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Perihelio.UI.Touch;

/// <summary>Un control que se arrastra por su cuenta, como una barra: ahí el dedo no pasa de página.</summary>
public interface IOwnsDrag
{
    /// <summary>Si un arrastre en esa dirección es suyo. Si no, sigue siendo de la página.</summary>
    bool Owns(Vector total);
}

/// <summary>Lo que se mueve mientras dura un gesto. Todo en píxeles de la pantalla de 800×480.</summary>
public interface IDrag
{
    void Move(Vector total);

    /// <param name="velocity">Píxeles por segundo al levantar el dedo.</param>
    void End(Vector total, Vector velocity);
}

/// <summary>
/// Distingue un toque de un arrastre. Hasta que el dedo no recorre unos milímetros no pasa nada; a partir de
/// ahí el gesto se queda con el dedo, y el botón que hubiera debajo ya no se pulsa.
/// </summary>
/// <param name="begin">Decide qué arrastrar, o null si ese gesto no hace nada.</param>
/// <param name="tap">Un toque que no ha acabado en arrastre: dónde y sobre qué.</param>
internal sealed class Swipes(Control stage, Func<Point, Vector, Visual, PointerType, IDrag?> begin, Action<Point, Visual> tap)
{
    /// <summary>Casi 3 milímetros: la yema del dedo rueda un poco al pulsar, y eso no es deslizar.</summary>
    private const double Threshold = 26;

    private readonly Stopwatch _watch = Stopwatch.StartNew();
    private Visual? _source;
    private Point _start;
    private IDrag? _drag;
    private Vector _total;
    private Vector _velocity;
    private TimeSpan _lastMove;

    public void Attach()
    {
        stage.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        stage.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        stage.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        stage.AddHandler(InputElement.PointerCaptureLostEvent, (_, e) =>
        {
            if (ReferenceEquals(e.Source, stage))
            {
                End(default);
            }
        });
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        _drag = null;
        _source = e.Source as Visual;
        _start = e.GetPosition(stage);
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        var total = e.GetPosition(stage) - _start;
        if (_source is not null)
        {
            if (Math.Max(Math.Abs(total.X), Math.Abs(total.Y)) < Threshold)
            {
                return;
            }

            var isOwned = _source.GetSelfAndVisualAncestors().OfType<IOwnsDrag>().Any(control => control.Owns(total));
            _drag = isOwned ? null : begin(_start, total, _source, e.Pointer.Type);
            _source = null;
            if (_drag is not null)
            {
                (_total, _velocity, _lastMove) = (total, default, _watch.Elapsed);
                e.Pointer.Capture(stage);
            }
        }

        if (_drag is null)
        {
            return;
        }

        var now = _watch.Elapsed;
        var seconds = (now - _lastMove).TotalSeconds;
        if (seconds > 0.001)
        {
            _velocity = (_velocity * 0.4) + ((total - _total) / seconds * 0.6);
            _lastMove = now;
        }

        _total = total;
        _drag.Move(total);
        e.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        var source = _source;
        _source = null;
        if (_drag is null)
        {
            if (source is not null)
            {
                tap(_start, source);
            }

            return;
        }

        // Si se ha parado antes de levantar el dedo, no hay impulso.
        End(_watch.Elapsed - _lastMove > TimeSpan.FromMilliseconds(90) ? default : _velocity);
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void End(Vector velocity)
    {
        var drag = _drag;
        _drag = null;
        drag?.End(_total, velocity);
    }
}
