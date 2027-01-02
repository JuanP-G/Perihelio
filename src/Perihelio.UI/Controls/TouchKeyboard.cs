using System.Diagnostics;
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

    /// <summary>Para contraseñas: con minúsculas, mayúsculas y todos los signos que pueden llevar.</summary>
    public static readonly StyledProperty<bool> IsFullProperty = AvaloniaProperty.Register<TouchKeyboard, bool>(nameof(IsFull));

    private static readonly string[] Capitals = ["1234567890", "QWERTYUIOP", "ASDFGHJKLÑ", "ZXCVBNM"];
    private static readonly string[] Letters = ["1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm"];
    private static readonly string[] Signs = ["1234567890", "@#$%&*()-_", "+=/\\|;:'\"!?", ".,<>[]{}~^`"];

    private static readonly TimeSpan DoubleTap = TimeSpan.FromMilliseconds(500);

    private Capital _capital;
    private long _shiftedAt;
    private bool _hasSigns;

    public TouchKeyboard() => Build();

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public bool IsFull
    {
        get => GetValue(IsFullProperty);
        set => SetValue(IsFullProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsFullProperty)
        {
            Build();
        }
    }

    private void Build()
    {
        string[] lines = !IsFull ? Capitals
            : _hasSigns ? Signs
            : _capital != Capital.No ? [.. Letters.Select(line => line.ToUpperInvariant())]
            : Letters;
        Children.Clear();
        Rows = lines.Length;
        foreach (var line in lines)
        {
            var keys = new Grid { ColumnSpacing = 6 };
            var isLast = line == lines[^1];
            if (isLast && IsFull && !_hasSigns)
            {
                var icon = new Path { Data = _capital == Capital.Locked ? Icons.ShiftLock : Icons.Shift };
                Switch(keys, icon, "Mayúsculas", 1.3, Shift).Classes.Set("main", _capital != Capital.No);
            }

            foreach (var letter in line)
            {
                Add(keys, letter.ToString(), letter.ToString(), letter.ToString(), 1);
            }

            if (isLast)
            {
                if (IsFull)
                {
                    Switch(keys, _hasSigns ? "abc" : "#+=", _hasSigns ? "Letras" : "Signos", 1.5, () => _hasSigns = !_hasSigns);
                }

                if (!_hasSigns)
                {
                    Add(keys, " ", IsFull ? "␣" : "espacio", "Espacio", IsFull ? 1.2 : 1.6);
                }

                Add(keys, Erase, new Path { Data = Icons.Erase }, "Borrar", 1.4);
            }

            Children.Add(keys);
        }
    }

    private void Add(Grid line, string key, object face, string name, double width)
    {
        var button = Place(line, face, name, width);
        button.CommandParameter = key;
        button.Bind(Button.CommandProperty, this.GetObservable(CommandProperty));
        if (_capital == Capital.Next && key != Erase)
        {
            // Como en el móvil: la mayúscula vale para una letra.
            button.Click += (_, _) => Change(() => _capital = Capital.No);
        }
    }

    private Button Switch(Grid line, object face, string name, double width, Action change)
    {
        var button = Place(line, face, name, width);
        button.Click += (_, _) => Change(change);
        return button;
    }

    /// <summary>Una vez, para la siguiente letra. Dos seguidas, hasta que se vuelva a tocar.</summary>
    private void Shift()
    {
        _capital = _capital switch
        {
            Capital.No => Capital.Next,
            Capital.Next when Stopwatch.GetElapsedTime(_shiftedAt) < DoubleTap => Capital.Locked,
            _ => Capital.No,
        };
        _shiftedAt = Stopwatch.GetTimestamp();
    }

    private void Change(Action change)
    {
        change();
        // La tecla que se acaba de tocar no puede desaparecer mientras todavía se está atendiendo.
        Avalonia.Threading.Dispatcher.UIThread.Post(Build);
    }

    private static Button Place(Grid line, object face, string name, double width)
    {
        var button = new Button { Classes = { "key" }, Content = face };
        AutomationProperties.SetName(button, name);
        Grid.SetColumn(button, line.ColumnDefinitions.Count);
        line.ColumnDefinitions.Add(new ColumnDefinition(width, GridUnitType.Star));
        line.Children.Add(button);
        return button;
    }

    private enum Capital
    {
        No,
        Next,
        Locked,
    }
}
