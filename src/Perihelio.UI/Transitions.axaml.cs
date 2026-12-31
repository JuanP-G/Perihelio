using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace Perihelio.UI;

public sealed partial class Transitions : Styles
{
    public Transitions() => AvaloniaXamlLoader.Load(this);
}
