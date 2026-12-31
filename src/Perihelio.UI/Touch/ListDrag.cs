using Avalonia;
using Avalonia.Controls;

namespace Perihelio.UI.Touch;

/// <summary>
/// Mueve una lista con el ratón como si fuera el dedo. Avalonia ya lo hace con pantallas táctiles, pero no
/// con el ratón, y sin esto las listas no se podrían deslizar en el simulador.
/// </summary>
internal sealed class ListDrag : IDrag
{
    private readonly ScrollViewer _list;
    private readonly double _start;
    private readonly Glide _glide;

    public ListDrag(ScrollViewer list)
    {
        _list = list;
        _start = list.Offset.Y;
        _glide = new Glide(list, y => list.Offset = new Vector(0, y));
    }

    public void Move(Vector total) => _glide.Jump(Limit(_start - total.Y));

    public void End(Vector total, Vector velocity)
    {
        if (Math.Abs(velocity.Y) > 100)
        {
            _glide.To(Limit(_list.Offset.Y - (velocity.Y * 0.25)), 450);
        }
    }

    private double Limit(double y) => Math.Clamp(y, 0, Math.Max(0, _list.Extent.Height - _list.Viewport.Height));
}
