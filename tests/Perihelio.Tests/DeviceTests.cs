using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Input.Raw;
using Avalonia.Platform;
using Avalonia.Rendering;
using Perihelio.Core.Audio;
using Perihelio.Core.Hardware;
using Perihelio.Device;

namespace Perihelio.Tests;

/// <summary>El programa del reloj, con una carpeta que imita los archivos del aparato.</summary>
public sealed class DeviceTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("perihelio-").FullName;

    private DeviceFiles Files => new(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>
    /// La esquina de arriba a la izquierda del dibujo queda abajo a la izquierda de la pantalla, que está montada de
    /// lado. Es lo mismo que hace el núcleo con su consola (fbcon=rotate:3).
    /// </summary>
    [Theory]
    [InlineData(Turn.Left, 0, 799)]
    [InlineData(Turn.Right, 479, 0)]
    public void Upright_panel_is_turned(Turn turn, int column, int row)
    {
        const int stride = 512;
        var drawing = Enumerable.Range(1, 800 * 480).Select(i => (uint)i).ToArray();
        var screen = new uint[stride * 800];
        ScreenTurn.Copy(drawing, 800, screen, stride, new PixelSize(480, 800), turn);

        Assert.Equal(1u, screen[(row * stride) + column]);
        Assert.Equal(800u * 480, screen[((799 - row) * stride) + 479 - column]);

        // Cada punto está una vez, y lo que sobra de cada fila no se toca.
        Assert.Equal(drawing, screen.Where(pixel => pixel != 0).Order());
        Assert.All(Enumerable.Range(0, 800), y => Assert.Equal(0u, screen[(y * stride) + 480]));
    }

    [Theory]
    [InlineData(Turn.None, 0, 0)]
    [InlineData(Turn.Over, 799, 479)]
    public void Landscape_panel_is_copied(Turn turn, int column, int row)
    {
        var drawing = Enumerable.Range(1, 800 * 480).Select(i => (uint)i).ToArray();
        var screen = new uint[drawing.Length];
        ScreenTurn.Copy(drawing, 800, screen, 800, new PixelSize(800, 480), turn);
        Assert.Equal(1u, screen[(row * 800) + column]);
        Assert.Equal(drawing, screen.Order());
    }

    [Fact]
    public void Drawing_reaches_the_screen_turned()
    {
        CreateScreen(480, 800);
        using var screen = new DeviceScreen(Files);
        Assert.Equal(new PixelSize(800, 480), screen.PixelSize);

        using var target = screen.CreateFramebufferRenderTarget();
        using (var drawing = target.Lock(default, out var properties))
        {
            Assert.False(properties.PreviousFrameIsRetained);
            Assert.Equal(new PixelSize(800, 480), drawing.Size);
            Marshal.WriteInt32(drawing.Address, 0x00AABBCC);
        }

        var shown = MemoryMarshal.Cast<byte, uint>(ReadShared(Files.Screen));
        Assert.Equal(0x00AABBCCu, shown[799 * 480]);
        using (target.Lock(default, out var properties))
        {
            Assert.True(properties.PreviousFrameIsRetained);
        }
    }

    [Fact]
    public void Without_a_screen_it_says_so() => Assert.ThrowsAny<IOException>(() => new DeviceScreen(Files));

    [Fact]
    public void Finger_goes_down_moves_and_goes_up()
    {
        var events = new InputEvents((x, y) => new Point(x, y));
        var seen = new List<(RawPointerEventType, Point)>();
        events.Touched += (type, point) => seen.Add((type, point));

        events.Read([.. Event(3, 0, 100), .. Event(3, 1, 200), .. Event(1, 0x14A, 1), .. Event(0, 0, 0)]);
        events.Read([.. Event(3, 0, 150), .. Event(0, 0, 0)]);
        events.Read([.. Event(1, 0x14A, 0), .. Event(0, 0, 0)]);
        events.Read([.. Event(3, 0, 10), .. Event(0, 0, 0)]); // Sin tocar no hay nada que mover.

        Assert.Equal(
            [
                (RawPointerEventType.TouchBegin, new Point(100, 200)),
                (RawPointerEventType.TouchUpdate, new Point(150, 200)),
                (RawPointerEventType.TouchEnd, new Point(150, 200)),
            ],
            seen);
    }

    /// <summary>Así lo cuenta el táctil del reloj, con un segundo dedo que no se sigue.</summary>
    [Fact]
    public void Follows_the_first_finger_as_the_clock_reports_it()
    {
        var events = new InputEvents((x, y) => new Point(x, y));
        var seen = new List<(RawPointerEventType, Point)>();
        events.Touched += (type, point) => seen.Add((type, point));
        byte[] other = [.. Event(3, 0x39, 1), .. Event(3, 0x35, 700), .. Event(3, 0x36, 400), .. Event(0, 2, 0)];

        events.Read([.. Event(3, 0x39, 0), .. Event(3, 0x35, 45), .. Event(3, 0x36, 66), .. Event(1, 0x14A, 1), .. Event(0, 2, 0), .. Event(0, 0, 0)]);
        events.Read([.. Event(3, 0x39, 0), .. Event(3, 0x35, 50), .. Event(3, 0x36, 70), .. Event(0, 2, 0), .. other, .. Event(0, 0, 0)]);
        events.Read([.. Event(1, 0x14A, 0), .. Event(0, 2, 0), .. Event(0, 0, 0)]);

        Assert.Equal(
            [
                (RawPointerEventType.TouchBegin, new Point(45, 66)),
                (RawPointerEventType.TouchUpdate, new Point(50, 70)),
                (RawPointerEventType.TouchEnd, new Point(50, 70)),
            ],
            seen);
    }

    /// <summary>Otras pantallas no mandan el aviso de contacto: numeran los dedos y mandan -1 al levantarlos.</summary>
    [Fact]
    public void Follows_the_first_finger_when_they_are_numbered()
    {
        var events = new InputEvents((x, y) => new Point(x, y));
        var seen = new List<(RawPointerEventType, Point)>();
        events.Touched += (type, point) => seen.Add((type, point));

        events.Read([.. Event(3, 0x39, 7), .. Event(3, 0x35, 45), .. Event(3, 0x36, 66), .. Event(0, 0, 0)]);
        events.Read([.. Event(3, 0x2F, 1), .. Event(3, 0x39, 8), .. Event(3, 0x35, 700), .. Event(0, 0, 0)]);
        events.Read([.. Event(3, 0x35, 710), .. Event(3, 0x39, -1), .. Event(0, 0, 0)]);
        events.Read([.. Event(3, 0x2F, 0), .. Event(3, 0x39, -1), .. Event(0, 0, 0)]);

        Assert.Equal([(RawPointerEventType.TouchBegin, new Point(45, 66)), (RawPointerEventType.TouchEnd, new Point(45, 66))], seen);
    }

    /// <summary>Cada botón de volumen está en un aparato distinto, y uno puede aparecer más tarde.</summary>
    [Fact]
    public async Task Buttons_work_on_any_device()
    {
        Create("dev/input/event0", [.. Event(1, 115, 1), .. Event(0, 0, 0), .. Event(1, 115, 0), .. Event(0, 0, 0)]);
        Create("dev/input/event1", [.. Event(1, 114, 1), .. Event(0, 0, 0)]);
        Create("dev/input/mice", Event(1, 113, 1));
        var pressed = new System.Collections.Concurrent.ConcurrentQueue<HardwareButton>();
        var input = new DeviceInput(Files);
        input.ButtonPressed += pressed.Enqueue;
        input.Start(() => new Size(800, 480), (_, _) => { });

        await Until(() => pressed.Count >= 2);
        Assert.Equal([HardwareButton.VolumeUp, HardwareButton.VolumeDown], pressed.Take(2).Order());
    }

    /// <summary>La luz que mide el sensor de este reloj: hay que encenderlo y multiplicar por su escala.</summary>
    [Fact]
    public void Light_sensor_is_turned_on_and_read()
    {
        const string sensor = "sys/bus/iio/devices/device0/";
        using var hardware = Hardware();
        Assert.Null(hardware.ReadLight());

        Create(sensor + "in_illuminance_raw", "247\n");
        Create(sensor + "in_illuminance_scale", "0.404858299\n");
        Create(sensor + "in_illuminance_en", "0\n");
        // Las primeras lecturas, recién encendido, no valen.
        Assert.Null(hardware.ReadLight());
        Assert.Null(hardware.ReadLight());
        Assert.Equal(100, hardware.ReadLight()!.Value, 0.01);
        Assert.Equal("1", File.ReadAllText(Path.Combine(_root, sensor, "in_illuminance_en")));

        File.Delete(Path.Combine(_root, sensor, "in_illuminance_raw"));
        Assert.Null(hardware.ReadLight());
    }

    /// <summary>Con el núcleo de Xiaomi, el sensor y el brillo están en otro sitio.</summary>
    [Fact]
    public void Light_and_brightness_work_with_the_original_kernel()
    {
        Create("sys/bus/platform/drivers/als_ps/als", "12\n");
        Create("sys/class/sensor/m_als_misc/alsactive", "0\n");
        Create("sys/class/leds/lcd-backlight/max_brightness", "255\n");
        Create("sys/class/leds/lcd-backlight/brightness", "102\n");
        using var hardware = Hardware();
        Assert.Null(hardware.ReadLight());
        Assert.Null(hardware.ReadLight());
        Assert.Equal(12, hardware.ReadLight());
        Assert.Equal("1", File.ReadAllText(Path.Combine(_root, "sys/class/sensor/m_als_misc/alsactive")));

        hardware.SetBrightness(0.5);
        Assert.Equal("128", File.ReadAllText(Path.Combine(_root, "sys/class/leds/lcd-backlight/brightness")));
        hardware.SetBrightness(0.001);
        Assert.Equal("5", File.ReadAllText(Path.Combine(_root, "sys/class/leds/lcd-backlight/brightness")));
    }

    [Theory]
    [InlineData(1, "16")]
    [InlineData(0.5, "8")]
    [InlineData(0.01, "1")] // El 0 apaga la pantalla: por poco que se pida, se tiene que ver.
    [InlineData(0, "0")]
    public void Brightness_uses_the_steps_of_the_screen(double level, string step)
    {
        Create("sys/class/backlight/backlight-lcd/max_brightness", "16\n");
        Create("sys/class/backlight/backlight-lcd/brightness", "9\n");
        using var hardware = Hardware();
        hardware.SetBrightness(level);
        Assert.Equal(step, File.ReadAllText(Path.Combine(_root, "sys/class/backlight/backlight-lcd/brightness")));
    }

    /// <summary>Un Linux sin configurar va en hora universal, y las alarmas sonarían tarde.</summary>
    [Fact]
    public void Time_is_spanish_unless_another_zone_is_chosen()
    {
        // Windows llama a las zonas de otra manera.
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal("Europe/Madrid", DeviceTime.Choose(TimeZoneInfo.Utc).Id);
        }

        // Canarias, que en invierno también coincide con la universal.
        var canary = TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "GMT Standard Time" : "Atlantic/Canary");
        Assert.Same(canary, DeviceTime.Choose(canary));
    }

    private static byte[] Event(ushort kind, ushort code, int value)
    {
        var data = new byte[InputEvents.Size];
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(data.Length - 8), kind);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(data.Length - 6), code);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(data.Length - 4), value);
        return data;
    }

    private static byte[] ReadShared(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++)
        {
            await Task.Delay(50);
        }

        Assert.True(done());
    }

    private DeviceHardware Hardware() =>
        new(Files, new DeviceInput(Files), new AlarmSound(new AlsaSpeaker()), action => action());

    private void CreateScreen(int width, int height)
    {
        Create("sys/class/graphics/fb0/virtual_size", $"{width},{height}\n");
        Create("sys/class/graphics/fb0/stride", $"{width * 4}\n");
        Create("sys/class/graphics/fb0/bits_per_pixel", "32\n");
        Create("dev/fb0", new byte[width * height * 4]);
    }

    private void Create(string path, string text) => Create(path, System.Text.Encoding.ASCII.GetBytes(text));

    private void Create(string path, byte[] content)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, content);
    }
}
