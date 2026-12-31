using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Perihelio.Device;

/// <summary>Las pocas cosas de Linux que no se pueden leer de un archivo.</summary>
internal static partial class Linux
{
    private const nuint SetConsoleMode = 0x4B3A;
    private const nint GraphicsMode = 1;

    // Lee los límites de un eje: _IOR('E', 0x40 + eje, struct input_absinfo).
    private const nuint ReadAxis = 0x8018_4540;

    // Lo que devuelve adjtimex si nadie ha puesto en hora el reloj.
    private const int ClockIsNotSynced = 5;

    /// <summary>Quita el texto y el cursor del arranque, que si no parpadea encima del reloj.</summary>
    public static void HideTextConsole(string path)
    {
        if (!OperatingSystem.IsLinux() || !File.Exists(path))
        {
            return;
        }

        try
        {
            using var console = File.OpenHandle(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            _ = ioctl(console, SetConsoleMode, GraphicsMode);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Solo estorba el cursor.
        }
    }

    /// <summary>Entre qué números se mueve un eje de la pantalla táctil, o null si no lo dice.</summary>
    public static unsafe (int Least, int Most)? AxisRange(SafeFileHandle device, int axis)
    {
        // struct input_absinfo: value, minimum, maximum, fuzz, flat, resolution.
        var info = stackalloc int[6];
        return OperatingSystem.IsLinux() && ioctl(device, ReadAxis + (nuint)axis, (nint)info) >= 0 && info[2] > info[1]
            ? (info[1], info[2])
            : null;
    }

    /// <summary>Si algún programa ha puesto en hora el reloj por internet, sea cual sea.</summary>
    public static unsafe bool IsClockSynced()
    {
        // struct timex: a cero solo pregunta. Mide 208 bytes; de sobra por si crece.
        var question = stackalloc byte[512];
        new Span<byte>(question, 512).Clear();
        return OperatingSystem.IsLinux() && adjtimex(question) is >= 0 and not ClockIsNotSynced;
    }

    [LibraryImport("libc", SetLastError = true)]
    private static partial int ioctl(SafeFileHandle device, nuint request, nint argument);

    [LibraryImport("libc", SetLastError = true)]
    private static unsafe partial int adjtimex(byte* question);
}
