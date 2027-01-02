using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Perihelio.Core.Hardware;
using Perihelio.Core.Updates;
using Perihelio.Core.Weather;
using Perihelio.UI;
using Perihelio.UI.Controls;

namespace Perihelio.Desktop;

/// <summary>El reloj dentro de su carcasa y, al lado, mandos para simular lo que pasa a su alrededor.</summary>
public sealed partial class SimulatorWindow : Window
{
    /// <summary>Lo que se puede elegir; null es el tiempo de verdad.</summary>
    private static readonly Sky?[] Skies = [null, .. Enum.GetValues<Sky>()];

    /// <summary>En el orden de <see cref="UpdateScenario"/>.</summary>
    private static readonly string[] Scenarios =
        ["Hay una versión nueva", "Ya tiene la última", "Falla al instalarla", "Sin wifi al buscarla", "No lleva nuestra firma", "Sin configurar (como está hoy)"];

    private readonly SimulatedDevice _device;
    private readonly SimulatedTime _time = new();
    private readonly SimulatedUpdater _updater;
    private SimulatedClock _clock;
    private bool _isClosed;

    public SimulatorWindow(SimulatedDevice device, SimulatedUpdater? updater = null)
    {
        InitializeComponent();
        Icon = new WindowIcon(PaintIcon());
        _device = device;
        _updater = updater ?? new SimulatedUpdater();

        WeatherChoice.ItemsSource = Skies.Select(sky => sky is { } value ? Texts.SkyName(value, isDay: true) : "El de verdad");
        WeatherChoice.SelectedIndex = 0;
        UpdateChoice.ItemsSource = Scenarios;
        UpdateChoice.SelectedIndex = (int)_updater.Scenario;
        Light.Value = Math.Log10(1 + 15);
        _clock = TurnOn();

        WeatherChoice.SelectionChanged += (_, _) => ForceWeather();
        Night.IsCheckedChanged += (_, _) => ForceWeather();
        Sensor.IsCheckedChanged += (_, _) => ShowLight();
        Light.ValueChanged += (_, _) => ShowLight();
        VolumeDown.Click += (_, _) => _clock.Hardware.Press(HardwareButton.VolumeDown);
        VolumeUp.Click += (_, _) => _clock.Hardware.Press(HardwareButton.VolumeUp);
        Mute.Click += (_, _) => _clock.Hardware.Press(HardwareButton.Mute);
        AddMinutes.Click += (_, _) => Move(TimeSpan.FromMinutes(10));
        AddHour.Click += (_, _) => Move(TimeSpan.FromHours(1));
        ToAlarm.Click += (_, _) => GoToAlarm();
        RealTime.Click += (_, _) => Move(-_time.Offset);
        Synced.IsCheckedChanged += (_, _) => ShowSync();
        UpdateChoice.SelectionChanged += (_, _) => _updater.Scenario = (UpdateScenario)UpdateChoice.SelectedIndex;
        ShowUpdates.Click += (_, _) => _clock.Model.ShowUpdates();
        ToNight.Click += (_, _) => GoToNight();
        _updater.RestartNeeded += (_, _) => Restart();

        Closed += (_, _) =>
        {
            _isClosed = true;
            _clock.Dispose();
            _updater.Dispose();
        };
    }

    private static RenderTargetBitmap PaintIcon()
    {
        var palette = Palette.For(Sky.PartlyCloudy, isDay: true);
        var icon = new Border
        {
            Width = 64,
            Height = 64,
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(palette.Top),
            Child = new Logo
            {
                Margin = new Thickness(8),
                Ink = new SolidColorBrush(palette.Ink),
                Sun = new SolidColorBrush(palette.Sun),
            },
        };
        icon.Measure(new Size(64, 64));
        icon.Arrange(new Rect(0, 0, 64, 64));
        var picture = new RenderTargetBitmap(new PixelSize(64, 64));
        picture.Render(icon);
        return picture;
    }

    private SimulatedClock TurnOn()
    {
        _clock = new SimulatedClock(_device, _time, _updater);
        _clock.Hardware.OutputChanged += (_, _) => ShowOutput();
        ScreenHost.Content = _clock.Screen;
        ForceWeather();
        ShowLight();
        ShowSync();
        ShowOutput();
        return _clock;
    }

    /// <summary>Como el de verdad: se apaga todo y se vuelve a encender con lo que estaba guardado.</summary>
    private async void Restart()
    {
        _clock.Dispose();
        ScreenHost.Content = null;
        UpdateChoice.SelectedIndex = (int)_updater.Scenario;
        Off.IsVisible = true;
        Controls.IsEnabled = false;
        await Task.Delay(_updater.OffTime);
        if (!_isClosed)
        {
            TurnOn();
            Off.IsVisible = false;
            Controls.IsEnabled = true;
        }
    }

    private void ForceWeather() => _clock.Weather.Force(Skies[WeatherChoice.SelectedIndex], isDay: Night.IsChecked != true);

    private void Move(TimeSpan change)
    {
        _time.Offset += change;
        _clock.Model.Refresh();
    }

    private void GoToAlarm()
    {
        if (_clock.Engine.NextRing is { } next)
        {
            Move(next - _time.GetUtcNow() - TimeSpan.FromSeconds(3));
        }
    }

    private void GoToNight()
    {
        var now = _time.GetLocalNow();
        var today = new DateTimeOffset(now.Date + UpdateSchedule.From.ToTimeSpan(), now.Offset);
        Move((today > now ? today : today.AddDays(1)) - now);
    }

    private void ShowLight()
    {
        _clock.Hardware.Light = Sensor.IsChecked == true ? Math.Pow(10, Light.Value) - 1 : null;
        LightText.Text = _clock.Hardware.Light is { } light ? $"Nivel {light:0}" : "Sin lectura";
    }

    private void ShowSync() => _clock.Hardware.IsTimeSynced = Synced.IsChecked == true;

    private void ShowOutput()
    {
        // Con 0 de brillo la pantalla real aún se ve algo; el simulador no llega a negro por eso.
        Dimmer.Opacity = (1 - _clock.Hardware.Brightness) * 0.75;
        Output.Text = $"Brillo: {_clock.Hardware.Brightness:P0}\nAlarma: {(_clock.Hardware.IsAlarmSoundOn ? "sonando" : "callada")}";
    }
}
