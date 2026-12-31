using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.LinuxFramebuffer;
using Avalonia.Threading;

namespace Perihelio.Device;

internal static class Program
{
    /// <summary>De sobra para las animaciones, y el procesador del reloj es quien lo dibuja todo.</summary>
    private const int FramesPerSecond = 30;

    public static int Main(string[] args)
    {
        var files = new DeviceFiles(Environment.GetEnvironmentVariable("PERIHELIO_RAIZ") ?? "/");
        try
        {
            using var screen = new DeviceScreen(files);
            var input = new DeviceInput(files);
            var program = AppBuilder.Configure(() => new App { Files = files, Input = input })
                .With(new LinuxFramebufferPlatformOptions { Fps = FramesPerSecond })
                .UseHarfBuzz()
                .WithInterFont();
            using var stop = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Close);
            using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Close);
            return program.StartLinuxDirect(args, screen, input);
        }
        catch (IOException error)
        {
            // Sin pantalla no hay nada que hacer. arranque.sh lo vuelve a intentar.
            Console.Error.WriteLine($"No se puede usar la pantalla: {error.Message}");
            return 1;
        }
    }

    /// <summary>Al apagar el aparato: se guardan los ajustes antes de irse.</summary>
    private static void Close(PosixSignalContext signal)
    {
        signal.Cancel = true;
        Dispatcher.UIThread.Post(() => (Application.Current?.ApplicationLifetime as IControlledApplicationLifetime)?.Shutdown());
    }
}
