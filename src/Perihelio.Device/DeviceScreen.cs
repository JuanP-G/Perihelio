using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.LinuxFramebuffer.Output;
using Avalonia.Platform;
using Avalonia.Platform.Surfaces;
using Microsoft.Win32.SafeHandles;

namespace Perihelio.Device;

/// <summary>Cómo es la pantalla por dentro.</summary>
/// <param name="Size">Lo que se ve, tal y como está montada.</param>
/// <param name="Stride">Bytes de cada fila.</param>
/// <param name="Pages">Cuántas pantallas enteras caben en su memoria.</param>
/// <param name="IsRedFirst">Si el rojo va delante del azul.</param>
public sealed record ScreenShape(PixelSize Size, int Stride, int Pages, bool IsRedFirst);

/// <summary>
/// La pantalla del reloj. Por dentro está montada en vertical (480×800), así que se dibuja tumbada en memoria y se
/// gira al copiarla. Avalonia solo sabe girar con tarjeta gráfica, y aquí no hay ninguna que funcione.
/// </summary>
public sealed unsafe class DeviceScreen : IOutputBackend, IFramebufferPlatformSurface, IDisposable
{
    private const int BytesPerPixel = 4;

    private readonly SafeFileHandle _screen;
    private readonly ScreenShape _shape;
    private readonly Turn _turn;
    private readonly nint _drawing;

    /// <summary>La memoria de la pantalla, o nada si es un archivo cualquiera, como en las pruebas.</summary>
    private readonly uint* _memory;

    private int _page;
    private bool _isDrawn;

    /// <exception cref="IOException">No hay pantalla, o no es como se espera.</exception>
    public DeviceScreen(DeviceFiles files)
    {
        _screen = File.OpenHandle(files.Screen, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        _shape = Linux.ReadScreen(_screen) ?? ReadShape(files);
        var (columns, rows) = (_shape.Size.Width, _shape.Size.Height);

        // El núcleo sabe cómo está montada, porque también gira su consola de texto (fbcon=rotate).
        var console = files.Read("class", "graphics", "fbcon", "rotate");
        _turn = rows > columns
            ? console == "1" ? Turn.Right : Turn.Left
            : console == "2" ? Turn.Over : Turn.None;
        PixelSize = _turn is Turn.Left or Turn.Right ? new PixelSize(rows, columns) : _shape.Size;

        // Con dos páginas se dibuja en la que no se ve, y nunca se enseña un dibujo a medias.
        _shape = _shape with { Pages = Math.Min(_shape.Pages, 2) };
        _memory = (uint*)Linux.MapScreen(_screen, (long)_shape.Stride * rows * _shape.Pages);
        _drawing = Marshal.AllocHGlobal(PixelSize.Width * PixelSize.Height * BytesPerPixel);
        Linux.HideTextConsole(files.Console);
    }

    public PixelSize PixelSize { get; }

    public double Scaling { get; set; } = 1;

    public IFramebufferRenderTarget CreateFramebufferRenderTarget() => new FuncFramebufferRenderTarget(Lock, true);

    public void Dispose()
    {
        // La memoria no se suelta: el hilo que dibuja puede seguir con ella, y el programa ya se acaba.
        _screen.Dispose();
    }

    private static ScreenShape ReadShape(DeviceFiles files)
    {
        var size = files.Read("class", "graphics", "fb0", "virtual_size")?.Split(',');
        return size is [var width, var height]
            && int.TryParse(width, out var columns) && int.TryParse(height, out var rows)
            && int.TryParse(files.Read("class", "graphics", "fb0", "stride"), out var stride)
            && files.Read("class", "graphics", "fb0", "bits_per_pixel") == "32"
            ? new ScreenShape(new PixelSize(columns, rows), stride, 1, IsRedFirst: false)
            : throw new IOException("no está, o no es de 32 bits por punto.");
    }

    private LockedFramebuffer Lock(IRenderTarget.RenderTargetSceneInfo scene, out FramebufferLockProperties properties)
    {
        properties = new FramebufferLockProperties(_isDrawn);
        _isDrawn = true;
        return new LockedFramebuffer(
            _drawing, PixelSize, PixelSize.Width * BytesPerPixel, new Vector(96, 96) * Scaling,
            _shape.IsRedFirst ? PixelFormats.Rgba8888 : PixelFormats.Bgra8888, AlphaFormat.Premul, Show);
    }

    private void Show()
    {
        if (_screen.IsClosed)
        {
            return;
        }

        var drawing = new ReadOnlySpan<uint>((void*)_drawing, PixelSize.Width * PixelSize.Height);
        var stride = _shape.Stride / BytesPerPixel;
        var length = stride * _shape.Size.Height;
        if (_memory is null)
        {
            var turned = new uint[length];
            ScreenTurn.Copy(drawing, PixelSize.Width, turned, stride, _shape.Size, _turn);
            RandomAccess.Write(_screen, MemoryMarshal.AsBytes(turned.AsSpan()), 0);
            return;
        }

        var page = _shape.Pages > 1 ? 1 - _page : 0;
        ScreenTurn.Copy(drawing, PixelSize.Width, new Span<uint>(_memory + (page * length), length), stride, _shape.Size, _turn);

        // También con una sola página: hay pantallas que no se enteran de lo nuevo hasta que se les avisa.
        Linux.ShowPage(_screen, page * _shape.Size.Height);
        _page = page;
    }
}
