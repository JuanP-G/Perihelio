using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.LinuxFramebuffer.Output;
using Avalonia.Platform;
using Avalonia.Platform.Surfaces;
using Microsoft.Win32.SafeHandles;

namespace Perihelio.Device;

/// <summary>
/// La pantalla del reloj. Por dentro está montada en vertical (480×800), así que se dibuja tumbada en memoria y se
/// gira al copiarla. Avalonia solo sabe girar con tarjeta gráfica, y aquí no hay ninguna que funcione.
/// </summary>
public sealed class DeviceScreen : IOutputBackend, IFramebufferPlatformSurface, IDisposable
{
    private const int BytesPerPixel = 4;

    private readonly SafeFileHandle _screen;
    private readonly PixelSize _panel;
    private readonly Turn _turn;
    private readonly int _panelStride;
    private readonly uint[] _turned;
    private readonly nint _drawing;
    private bool _isDrawn;

    /// <exception cref="IOException">No hay pantalla, o no es como se espera.</exception>
    public DeviceScreen(DeviceFiles files)
    {
        var size = files.Read("class", "graphics", "fb0", "virtual_size")?.Split(',');
        if (size is not [var width, var height]
            || !int.TryParse(width, out var columns) || !int.TryParse(height, out var rows)
            || !int.TryParse(files.Read("class", "graphics", "fb0", "stride"), out var stride)
            || files.Read("class", "graphics", "fb0", "bits_per_pixel") != "32")
        {
            throw new IOException("no está, o no es de 32 bits por punto.");
        }

        _panel = new PixelSize(columns, rows);
        _panelStride = stride / BytesPerPixel;

        // El núcleo sabe cómo está montada, porque también gira su consola de texto (fbcon=rotate).
        var console = files.Read("class", "graphics", "fbcon", "rotate");
        _turn = rows > columns
            ? console == "1" ? Turn.Right : Turn.Left
            : console == "2" ? Turn.Over : Turn.None;
        PixelSize = _turn is Turn.Left or Turn.Right ? new PixelSize(rows, columns) : _panel;

        _turned = new uint[_panelStride * rows];
        _screen = File.OpenHandle(files.Screen, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        _drawing = Marshal.AllocHGlobal(PixelSize.Width * PixelSize.Height * BytesPerPixel);
        Linux.HideTextConsole(files.Console);
    }

    public PixelSize PixelSize { get; }

    public double Scaling { get; set; } = 1;

    public IFramebufferRenderTarget CreateFramebufferRenderTarget() => new FuncFramebufferRenderTarget(Lock, true);

    public void Dispose()
    {
        // La memoria del dibujo no se suelta: el hilo que dibuja puede seguir con ella, y el programa ya se acaba.
        _screen.Dispose();
    }

    private LockedFramebuffer Lock(IRenderTarget.RenderTargetSceneInfo scene, out FramebufferLockProperties properties)
    {
        properties = new FramebufferLockProperties(_isDrawn);
        _isDrawn = true;
        return new LockedFramebuffer(
            _drawing, PixelSize, PixelSize.Width * BytesPerPixel, new Vector(96, 96) * Scaling,
            PixelFormats.Bgra8888, AlphaFormat.Premul, Show);
    }

    private unsafe void Show()
    {
        var drawing = new ReadOnlySpan<uint>((void*)_drawing, PixelSize.Width * PixelSize.Height);
        ScreenTurn.Copy(drawing, PixelSize.Width, _turned, _panelStride, _panel, _turn);
        if (!_screen.IsClosed)
        {
            RandomAccess.Write(_screen, MemoryMarshal.AsBytes(_turned.AsSpan()), 0);
        }
    }
}
