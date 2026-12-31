using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Perihelio.Device;

public sealed partial class App : Application
{
    private DeviceClock? _clock;

    public required DeviceFiles Files { get; init; }

    public required DeviceInput Input { get; init; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime screen and IControlledApplicationLifetime program)
        {
            _clock = new DeviceClock(Files, Input, () => program.Shutdown());
            program.Exit += (_, _) => _clock.Dispose();
            screen.MainView = _clock.Screen;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
