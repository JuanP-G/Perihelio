using System.Diagnostics;
using Avalonia.Controls;

namespace Perihelio.UI.Touch;

/// <summary>
/// Lleva un valor de un sitio a otro frenando al llegar. Va por tiempo y no por fotogramas: en un procesador
/// lento se ve con menos pasos, pero tarda lo mismo. Un fotograma muy largo no cuenta entero: montar una
/// página puede tardar más que su propia entrada, y no se vería.
/// </summary>
public sealed class Glide(Control owner, Action<double> apply)
{
    private const double LongestStep = 50;

    private readonly Stopwatch _watch = new();
    private bool _isMoving;
    private double _from;
    private double _to;
    private double _milliseconds;
    private double _elapsed;
    private Action? _done;

    /// <summary>Las pruebas lo apagan para que todo llegue a su sitio en el acto.</summary>
    public static bool IsEnabled { get; set; } = true;

    public double Value { get; private set; }

    public void Jump(double value)
    {
        Stop();
        Set(value);
    }

    public void To(double target, double milliseconds = 200, Action? done = null)
    {
        if (!IsEnabled || TopLevel.GetTopLevel(owner) is not { } top)
        {
            Jump(target);
            done?.Invoke();
            return;
        }

        (_from, _to, _milliseconds, _done) = (Value, target, milliseconds, done);
        _elapsed = 0;
        if (!_isMoving)
        {
            _isMoving = true;
            _watch.Restart();
            top.RequestAnimationFrame(_ => Step(top));
        }
    }

    /// <summary>Llega ya a donde iba.</summary>
    public void Finish()
    {
        if (_isMoving)
        {
            var done = _done;
            Jump(_to);
            done?.Invoke();
        }
    }

    private void Step(TopLevel top)
    {
        if (!_isMoving)
        {
            return;
        }

        // Cada paso avanza algo, porque Avalonia solo da el fotograma siguiente si en este ha cambiado algo.
        _elapsed += Math.Clamp(_watch.Elapsed.TotalMilliseconds, 4, LongestStep);
        _watch.Restart();
        var progress = Math.Min(1, _elapsed / _milliseconds);
        Set(_from + ((_to - _from) * (1 - Math.Pow(1 - progress, 3))));
        if (progress < 1)
        {
            top.RequestAnimationFrame(_ => Step(top));
            return;
        }

        var done = _done;
        Stop();
        done?.Invoke();
    }

    private void Stop()
    {
        _isMoving = false;
        _done = null;
        _watch.Reset();
    }

    private void Set(double value)
    {
        Value = value;
        apply(value);
    }
}
