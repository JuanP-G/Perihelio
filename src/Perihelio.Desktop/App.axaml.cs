using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Perihelio.Core.Alarms;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;
using Perihelio.Core.Weather;

namespace Perihelio.Desktop;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Perihelio");
            desktop.MainWindow = new SimulatorWindow(new SimulatedDevice(
                new JsonAlarmStore(Path.Combine(folder, "alarmas.json")),
                new FileCityStore(Path.Combine(folder, "ciudad.txt")),
                new JsonSettingsStore(Path.Combine(folder, "ajustes.json")),
                new OpenMeteo(OpenMeteo.CreateClient(), TimeProvider.System),
                new FfmpegDecoder(),
                new WaveOutSpeaker()));
        }

        base.OnFrameworkInitializationCompleted();
    }
}
