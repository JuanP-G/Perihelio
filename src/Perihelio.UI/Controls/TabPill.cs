using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Perihelio.UI.Touch;

namespace Perihelio.UI.Controls;

/// <summary>El fondo de la pestaña elegida, que va de una a otra. Se pone debajo de las pestañas.</summary>
public sealed class TabPill : Control
{
    public static readonly StyledProperty<ItemsControl?> TabsProperty =
        AvaloniaProperty.Register<TabPill, ItemsControl?>(nameof(Tabs));

    public static readonly StyledProperty<int> IndexProperty =
        AvaloniaProperty.Register<TabPill, int>(nameof(Index));

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<TabPill, IBrush?>(nameof(Fill));

    private readonly Glide _glide;
    private Rect _from;

    static TabPill() => AffectsRender<TabPill>(IndexProperty, FillProperty);

    public TabPill()
    {
        _glide = new Glide(this, _ => InvalidateVisual());
        _glide.Jump(1);
    }

    public ItemsControl? Tabs
    {
        get => GetValue(TabsProperty);
        set => SetValue(TabsProperty, value);
    }

    public int Index
    {
        get => GetValue(IndexProperty);
        set => SetValue(IndexProperty, value);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var place = Place(Index);
        context.DrawRectangle(Fill, null, place, place.Height / 2, place.Height / 2);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IndexProperty && IsLoaded)
        {
            _from = Place(change.GetOldValue<int>());
            _glide.Jump(0);
            _glide.To(1, 240);
        }
    }

    /// <summary>Dónde está el fondo ahora mismo, de camino a esa pestaña.</summary>
    private Rect Place(int index)
    {
        var to = Tabs?.ContainerFromIndex(index)?.Bounds ?? default;
        return _glide.Value >= 1
            ? to
            : new Rect(_from.TopLeft + ((to.TopLeft - _from.TopLeft) * _glide.Value), to.Size + ((_from.Size - to.Size) * (1 - _glide.Value)));
    }
}
