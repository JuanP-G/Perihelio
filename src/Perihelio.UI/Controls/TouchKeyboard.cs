using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Path = Avalonia.Controls.Shapes.Path;

namespace Perihelio.UI.Controls;

/// <summary>El teclado de la pantalla. Cada tecla llama a <see cref="Command"/> con lo que se ha tocado.</summary>
public sealed class TouchKeyboard : UniformGrid
{
    public const string Erase = "\b";

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<TouchKeyboard, ICommand?>(nameof(Command));

    private static readonly string[] Lines = ["1234567890", "QWERTYUIOP", "ASDFGHJKLÑ", "ZXCVBNM"];

    public TouchKeyboard()
    {
        Rows = Lines.Length;
        foreach (var line in Lines)
        {
            var keys = new Grid { ColumnSpacing = 8 };
            foreach (var letter in line)
            {
                Add(keys, letter.ToString(), letter.ToString(), letter.ToString(), 1);
            }

            if (line == Lines[^1])
            {
                Add(keys, " ", "espacio", "Espacio", 1.6);
                Add(keys, Erase, new Path { Data = Icons.Erase }, "Borrar", 1.4);
            }

            Children.Add(keys);
        }
    }

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    private void Add(Grid line, string key, object face, string name, double width)
    {
        var button = new Button { Classes = { "key" }, Content = face, CommandParameter = key };
        button.Bind(Button.CommandProperty, this.GetObservable(CommandProperty));
        AutomationProperties.SetName(button, name);
        Grid.SetColumn(button, line.ColumnDefinitions.Count);
        line.ColumnDefinitions.Add(new ColumnDefinition(width, GridUnitType.Star));
        line.Children.Add(button);
    }
}
