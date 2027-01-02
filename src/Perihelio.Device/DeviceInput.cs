using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.LinuxFramebuffer.Input;
using Perihelio.Core.Hardware;

namespace Perihelio.Device;

/// <summary>
/// El dedo y los botones. Cada uno es un archivo de /dev/input que se queda esperando hasta que pasa algo, así que
/// cada uno tiene su hilo. No hace falta saber cuál es cuál.
/// </summary>
public sealed class DeviceInput(DeviceFiles files) : IInputBackend
{
    private static readonly TimeSpan LookAgainAfter = TimeSpan.FromSeconds(3);

    private readonly TouchDevice _touch = new();
    private readonly HashSet<string> _open = [];
    private IInputRoot? _root;

    /// <summary>Avisa desde otro hilo.</summary>
    public event Action<HardwareButton>? ButtonPressed;

    public void SetInputRoot(IInputRoot root) => _root = root;

    public void Initialize(IScreenInfoProvider info, Action<RawInputEventArgs> onInput) => Start(() => info.ScaledSize, (type, point) =>
    {
        if (_root is { } root)
        {
            onInput(new RawTouchEventArgs(
                _touch, (ulong)Environment.TickCount64, root, type, point, RawInputModifiers.None, rawPointerId: 1));
        }
    });

    /// <param name="touched">Se llama desde otro hilo.</param>
    public void Start(Func<Size> screen, Action<RawPointerEventType, Point> touched) => Run("Entrada", () =>
    {
        // Se vuelve a mirar cada poco: un controlador puede cargarse después que este programa, o volver tras fallar.
        while (true)
        {
            foreach (var path in Devices())
            {
                lock (_open)
                {
                    if (!_open.Add(path))
                    {
                        continue;
                    }
                }

                Run(Path.GetFileName(path), () => Listen(path, screen, touched));
            }

            Thread.Sleep(LookAgainAfter);
        }
    });

    private static void Run(string name, ThreadStart work) => new Thread(work) { IsBackground = true, Name = name }.Start();

    private string[] Devices()
    {
        try
        {
            return Directory.GetFiles(files.Inputs, "event*");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void Listen(string path, Func<Size> screen, Action<RawPointerEventType, Point> touched)
    {
        try
        {
            using var device = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var x = Linux.AxisRange(device, InputEvents.FingerX) ?? Linux.AxisRange(device, InputEvents.AxisX);
            var y = Linux.AxisRange(device, InputEvents.FingerY) ?? Linux.AxisRange(device, InputEvents.AxisY);
            var events = new InputEvents((column, row) => new Point(
                OnScreen(column, x, screen().Width), OnScreen(row, y, screen().Height)));
            events.Touched += touched;
            events.Pressed += button => ButtonPressed?.Invoke(button);

            using var stream = new FileStream(device, FileAccess.Read, bufferSize: 0);
            var buffer = new byte[InputEvents.Size * 32];
            while (stream.Read(buffer) is > 0 and var length)
            {
                events.Read(buffer.AsSpan(0, length));
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Se ha desconectado o no deja leerlo: se intenta otra vez en la próxima vuelta.
        }

        lock (_open)
        {
            _open.Remove(path);
        }
    }

    /// <summary>El controlador ya da los ejes con la pantalla tumbada; solo falta pasarlos a su tamaño.</summary>
    private static double OnScreen(int value, (int Least, int Most)? range, double length) => range is { } axis
        ? (value - axis.Least) * length / (axis.Most - axis.Least)
        : value;
}
