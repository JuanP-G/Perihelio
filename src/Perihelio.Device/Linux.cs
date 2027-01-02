using System.Runtime.InteropServices;
using Avalonia;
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

    private const nuint ReadScreenShape = 0x4600;
    private const nuint WriteScreenShape = 0x4601;
    private const nuint ReadScreenMemory = 0x4602;
    private const int ReadAndWrite = 3;
    private const int Shared = 1;

    /// <summary>Cómo dice la pantalla que es, o null si no es una pantalla o no es de 32 bits por punto.</summary>
    public static unsafe ScreenShape? ReadScreen(SafeFileHandle screen)
    {
        // struct fb_var_screeninfo: ancho, alto, ancho y alto de la memoria, desplazamientos, bits, ..., dónde va el rojo.
        var shape = stackalloc int[40];
        // struct fb_fix_screeninfo: un nombre, una dirección, cuánta memoria hay, ..., bytes por fila.
        var memory = stackalloc byte[128];
        if (!OperatingSystem.IsLinux() || ioctl(screen, ReadScreenShape, (nint)shape) < 0
            || ioctl(screen, ReadScreenMemory, (nint)memory) < 0)
        {
            return null;
        }

        var (size, bits) = (new PixelSize(shape[0], shape[1]), shape[6]);
        var available = *(uint*)(memory + 16 + IntPtr.Size);
        var stride = *(int*)(memory + 40 + IntPtr.Size);
        if (bits != 32 || size.Width <= 0 || size.Height <= 0 || stride < size.Width * 4)
        {
            return null;
        }

        var pages = Math.Min(shape[3] / size.Height, (int)(available / ((long)stride * size.Height)));
        return pages < 1 ? null : new ScreenShape(size, stride, pages, IsRedFirst: shape[8] == 0);
    }

    /// <summary>La memoria de la pantalla, o cero si no es una pantalla.</summary>
    public static nint MapScreen(SafeFileHandle screen, long length)
    {
        var memory = OperatingSystem.IsLinux() && ReadScreen(screen) is not null
            ? mmap(0, (nuint)length, ReadAndWrite, Shared, screen, 0)
            : 0;
        return memory == -1 ? 0 : memory;
    }

    /// <summary>Enseña la parte de la memoria que empieza en esa fila.</summary>
    public static unsafe void ShowPage(SafeFileHandle screen, int row)
    {
        // Como lo hace la recuperación original de este reloj.
        var shape = stackalloc int[40];
        if (ioctl(screen, ReadScreenShape, (nint)shape) >= 0)
        {
            const int yOffset = 5;
            const int activate = 21;
            const int onNextRefresh = 16;
            shape[yOffset] = row;
            shape[activate] = onNextRefresh;
            _ = ioctl(screen, WriteScreenShape, (nint)shape);
        }
    }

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
    private static partial nint mmap(nint address, nuint length, int protection, int flags, SafeFileHandle file, long offset);

    [LibraryImport("libc", SetLastError = true)]
    private static unsafe partial int adjtimex(byte* question);
}
