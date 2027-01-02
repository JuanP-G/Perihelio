using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Perihelio.Core.Alarms;
using Perihelio.Core.Hardware;
using Perihelio.Core.Network;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;
using Perihelio.Core.Updates;
using Perihelio.Core.Weather;
using Perihelio.Desktop;
using Perihelio.UI;
using Perihelio.UI.Controls;
using Perihelio.UI.Touch;
using Perihelio.UI.ViewModels;
using Perihelio.UI.Views;

namespace Perihelio.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHarfBuzz()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
        .WithInterFont();
}

public sealed class ScreenFixture : IDisposable
{
    public HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew(typeof(TestApp));

    /// <summary>Sin deslizamientos: cada cosa llega a su sitio en el acto.</summary>
    public ScreenFixture() => Glide.IsEnabled = false;

    public void Dispose() => Session.Dispose();
}

/// <summary>
/// La interfaz de verdad, sin abrir ventanas. Cada prueba deja además una captura de 800×480 en la carpeta
/// «capturas» de la salida, para poder mirarla.
/// </summary>
public sealed class ScreenTests(ScreenFixture fixture) : IClassFixture<ScreenFixture>
{
    public static TheoryData<Sky, bool> Skies()
    {
        var data = new TheoryData<Sky, bool>();
        foreach (var sky in Enum.GetValues<Sky>())
        {
            data.Add(sky, true);
            data.Add(sky, false);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Skies))]
    public Task Home_shows_the_weather(Sky sky, bool isDay) => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 30, isDay ? 10 : 22, 9), 200, Samples);
        screen.Weather.Set(new WeatherReport(12.4, sky, isDay, screen.Time.Now));
        screen.Sky.Seconds = 7;
        await screen.Capture($"cielo-{(int)sky}-{sky}-{(isDay ? "dia" : "noche")}");

        Assert.Contains("12°", screen.Texts());
        Assert.DoesNotContain(Texts.SkyName(sky, isDay), screen.Texts());
        Assert.Equal(SkyView.FramesPerSecond(sky) > 0, screen.Sky.IsMoving);
    });

    [Fact]
    public Task Dark_room_turns_red_and_still() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 3, 15), 0, Samples);
        screen.Weather.Set(new WeatherReport(-0.3, Sky.Rain, false, screen.Time.Now));
        await screen.Capture("a-oscuras");
        Assert.Equal(Palette.Dark, screen.Clock.Palette);
        Assert.False(screen.Sky.IsMoving);
        Assert.Contains("0°", screen.Texts());
    });

    [Fact]
    public Task Sky_stops_when_another_page_covers_it() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 0), 200, Samples);
        screen.Weather.Set(new WeatherReport(5, Sky.Rain, true, screen.Time.Now));
        var sky = screen.Sky;
        Assert.True(sky.IsMoving);
        screen.OpenAlarms();
        Assert.False(sky.IsMoving);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Home_says_when_the_time_may_be_wrong() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, []);
        screen.Hardware.IsTimeSynced = false;
        await screen.Capture("sin-datos");
        Assert.Contains("Hora sin comprobar", screen.Texts());
    });

    [Fact]
    public Task City_is_chosen_from_the_list() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, []);
        screen.TapText("Elige ciudad");
        await screen.Capture("ciudades");
        screen.TapText("Almería");
        Assert.Equal("Almería", screen.Weather.City?.Name);
        Assert.IsType<HomeViewModel>(screen.Clock.Page);
    });

    [Fact]
    public Task Forecast_opens_from_the_temperature() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2027, 1, 2, 16, 20), 60, []);
        screen.Weather.Choose(City.All.First(city => city.Name == "Madrid"));
        var start = new DateTimeOffset(2027, 1, 2, 15, 0, 0, TimeSpan.FromHours(1));
        var skies = Enum.GetValues<Sky>();
        screen.Weather.Set(new WeatherReport(11.7, Sky.Cloudy, true, screen.Time.Now)
        {
            Forecast = new Forecast(
                TimeSpan.FromHours(1),
                [.. Enumerable.Range(0, 20).Select(i => new HourForecast(start.AddHours(i), 12 - i, skies[i % 8], i is < 3 or > 17, i * 5))],
                [.. Enumerable.Range(0, 7).Select(i => new DayForecast(new DateOnly(2027, 1, 2).AddDays(i), i - 3, 9 + i, skies[i], i * 15))]),
        });
        screen.TapText("12°");
        await screen.Capture("tiempo");
        var page = Assert.IsType<WeatherViewModel>(screen.Clock.Page);
        Assert.Equal(("Ahora", "17:00", 16), (page.Hours[0].Time, page.Hours[1].Time, page.Hours.Count));
        Assert.Equal(["Hoy", "Mañana", "Lunes"], page.Days.Take(3).Select(day => day.Name));
        screen.Drag(400, 420, 400, 60);
        await screen.Capture("tiempo-dias");

        // Mientras llega el de otra ciudad, lo dice. Y se vuelve deslizando.
        page.ChooseCityCommand.Execute(null);
        screen.TapText("Almería");
        screen.Weather.Set(null);
        await screen.Capture("tiempo-sin-datos");
        Assert.Contains("Sin datos del tiempo", screen.Texts());
        screen.Drag(200, 300, 600, 300);
        Assert.IsType<HomeViewModel>(screen.Clock.Page);
    });

    /// <summary>El altavoz del reloj solo puede usarlo uno: la radio se calla un momento y vuelve sola.</summary>
    [Fact]
    public Task Tone_is_heard_with_the_radio_on() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2027, 1, 4, 7, 29), 60, [Make.Alarm(7, 30, WeekDays.All)]);
        screen.Radio.Play(Station.All[0]);
        screen.Radio.Become(RadioState.Playing);
        screen.OpenAlarms();
        screen.TapText("Nueva");
        screen.TapText("Marimba");
        screen.TapText("Arpa");
        screen.TapText("Marimba");
        Assert.True(screen.Hardware.IsAlarmSoundOn);
        Assert.Equal(RadioState.Stopped, screen.Radio.State);
        screen.Time.Now += TimeSpan.FromSeconds(7);
        screen.Clock.Refresh();
        Assert.False(screen.Hardware.IsAlarmSoundOn);
        Assert.Equal((RadioState.Connecting, Station.All[0]), (screen.Radio.State, screen.Radio.Station));

        // Si salta una alarma a media prueba, la radio ya no vuelve.
        screen.TapText("Arpa");
        screen.Time.Now += TimeSpan.FromSeconds(55);
        screen.Clock.Refresh();
        Assert.IsType<RingingViewModel>(screen.Clock.Page);
        Assert.Equal((RadioState.Stopped, true), (screen.Radio.State, screen.Hardware.IsAlarmSoundOn));
        screen.Hardware.Press(HardwareButton.Mute);
        screen.Clock.Refresh();
        Assert.Equal((RadioState.Stopped, false), (screen.Radio.State, screen.Hardware.IsAlarmSoundOn));
        return Task.CompletedTask;
    });

    [Fact]
    public void Trying_a_tone_does_not_forget_when_the_radio_goes_off()
    {
        var time = ManualTime.At(2027, 1, 4, 23, 0);
        var radio = new FakeRadio();
        var control = new RadioControl(radio, new SleepTimer(time, radio), new Preferences(time, new MemorySettings()));
        control.Play(Station.All[0]);
        control.Sleep.Set(30);
        control.Pause();
        control.Tick();
        control.Resume(plays: true);
        control.Tick();
        Assert.True(control.IsOn);
        time.Now += TimeSpan.FromMinutes(30);
        control.Tick();
        Assert.False(control.IsOn);
    }

    /// <summary>
    /// Cuánto cuesta un fotograma, dibujando con el procesador como en el reloj. No comprueba nada: deja los
    /// números en «capturas/coste.txt» para comparar unos cielos con otros.
    /// </summary>
    [Fact]
    public Task Frame_cost() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 30, 10, 9), 200, Samples);
        var lines = new List<string> { "cielo\tms por fotograma\tfotogramas/s\t% de un núcleo de este PC" };
        foreach (var sky in Enum.GetValues<Sky>())
        {
            screen.Weather.Set(new WeatherReport(12, sky, true, screen.Time.Now));
            screen.Render(3);
            const int frames = 40;
            var watch = Stopwatch.StartNew();
            screen.Render(frames);
            var cost = watch.Elapsed.TotalMilliseconds / frames;
            var perSecond = SkyView.FramesPerSecond(sky);
            lines.Add($"{sky}\t{cost:0.00}\t{perSecond}\t{cost * perSecond / 10:0.0}");
        }

        File.WriteAllLines(Path.Combine(Captures, "coste.txt"), lines);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Alarm_can_be_created_with_the_finger() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 22, 48), 40, Samples);
        screen.OpenAlarms();
        await screen.Capture("alarmas");
        Assert.IsType<AlarmListViewModel>(screen.Clock.Page);

        screen.TapText("Nueva");
        screen.TapText("L");
        screen.TapText("X");

        // La rueda de la hora sube dos y la de los minutos baja a «59» tocando el número de arriba.
        var wheel = screen.Center(screen.Find<NumberWheel>());
        screen.Drag(wheel.X, wheel.Y, wheel.X, wheel.Y - 168);
        screen.Tap(wheel.X + 200, wheel.Y - 84);
        await screen.Capture("alarma-nueva");
        screen.TapText("Guardar");

        var created = Assert.Single(screen.Engine.Alarms, alarm => alarm.Days == (WeekDays.Monday | WeekDays.Wednesday));
        Assert.Equal(new TimeOnly(1, 59), created.Time);
    });

    [Fact]
    public Task Ringing_alarm_can_be_snoozed_and_shows_until_when() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2027, 1, 4, 7, 29), 60, Samples);
        screen.Time.Now += TimeSpan.FromMinutes(1);
        screen.Clock.Refresh();
        await screen.Capture("sonando");
        Assert.True(screen.Hardware.IsAlarmSoundOn);

        screen.TapText("Posponer 9 min");
        await screen.Capture("pospuesta");
        Assert.False(screen.Hardware.IsAlarmSoundOn);
        Assert.Contains("07:39", screen.Texts());
    });

    [Fact]
    public Task Physical_buttons_snooze_and_stop() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2027, 1, 4, 7, 29), 60, Samples);
        screen.Engine.Ring();
        screen.Hardware.Press(HardwareButton.VolumeUp);
        Assert.NotNull(screen.Engine.SnoozedUntil);
        screen.Hardware.Press(HardwareButton.Mute);
        Assert.Null(screen.Engine.SnoozedUntil);
        Assert.False(screen.Engine.IsRinging);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Forgotten_page_goes_back_to_the_time() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 0), 60, Samples);
        screen.OpenAlarms();
        Assert.IsType<AlarmListViewModel>(screen.Clock.Page);
        screen.Time.Now += TimeSpan.FromSeconds(61);
        screen.Clock.Refresh();
        Assert.IsType<HomeViewModel>(screen.Clock.Page);
        return Task.CompletedTask;
    });

    /// <summary>El reloj es lento: mientras no cambie el minuto, no debe redibujarse nada.</summary>
    [Fact]
    public Task Nothing_changes_within_the_same_minute() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 0), 60, Samples);
        screen.Radio.Play(Station.All[0]);
        screen.Radio.Become(RadioState.Playing);
        var changes = new List<string?>();
        screen.Clock.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        screen.Clock.Panel.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        ((HomeViewModel)screen.Clock.Page).PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        for (var second = 1; second < 60; second++)
        {
            screen.Time.Now += TimeSpan.FromSeconds(1);
            screen.Clock.Refresh();
        }

        Assert.Empty(changes);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Simulator() => Run(async () =>
    {
        var window = new SimulatorWindow(Device());
        window.Show();
        await Save(window, "simulador");
        window.Close();
    });

    /// <summary>De madrugada y sin tocar nada: busca, baja, instala, se reinicia y sigue teniendo las alarmas.</summary>
    [Fact]
    public Task Simulator_updates_itself_at_night_and_restarts() => Run(async () =>
    {
        var updater = new SimulatedUpdater(speed: 0.05);
        var device = Device();
        var window = new SimulatorWindow(device, updater);
        window.Show();
        var before = Shown();
        Press("ToNight");
        // «Disponible» puede durar un instante: si justo toca el segundo siguiente, ya la está bajando.
        await Wait(() => updater.State is UpdateState.Available or UpdateState.Downloading or UpdateState.Installing or UpdateState.Installed);
        Press("ShowUpdates");
        await Save(window, "simulador-actualizacion");
        Press("AddMinutes"); // Igual que esperar al segundo siguiente.
        await Wait(() => window.FindControl<Viewbox>("Off")!.IsVisible);
        Assert.False(window.FindControl<StackPanel>("Controls")!.IsEnabled);
        await Save(window, "simulador-reinicio");
        await Wait(() => Shown() is { } now && now != before);
        Assert.False(window.FindControl<Viewbox>("Off")!.IsVisible);
        await Wait(() => updater.State == UpdateState.UpToDate); // Recién arrancado vuelve a buscar, y ya no hay nada.
        Assert.Equal(AppVersion.Current, updater.Version);
        Assert.Equal((int)UpdateScenario.None, window.FindControl<ComboBox>("UpdateChoice")!.SelectedIndex);

        var clock = (ClockViewModel)Shown()!.DataContext!;
        Assert.IsType<HomeViewModel>(clock.Page);
        clock.Swipe(toLeft: false);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("De lunes a viernes", window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text));

        // La siguiente alarma suena en el reloj nuevo; el de antes del reinicio está apagado del todo.
        Press("ToAlarm");
        await Wait(() => clock.Page is RingingViewModel);
        Assert.IsNotType<RingingViewModel>(((ClockViewModel)before!.DataContext!).Page);
        window.Close();

        ClockScreen? Shown() => window.FindControl<ContentControl>("ScreenHost")!.Content as ClockScreen;

        void Press(string name)
        {
            window.FindControl<Button>(name)!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        // Sin ocupar el hilo de la pantalla, para que corra el temporizador de cada segundo.
        static async Task Wait(Func<bool> condition)
        {
            for (var i = 0; i < 500 && !condition(); i++)
            {
                await Task.Delay(20);
            }

            Assert.True(condition());
        }
    });

    private static SimulatedDevice Device() => new(
        new MemoryStore(Samples), new NoCity(), new MemorySettings(), new NoWeather(), new NoStream(), new SilentSpeaker());

    [Fact]
    public void Every_palette_can_be_read() => Assert.All(Palette.All, palette =>
    {
        // A oscuras los textos secundarios van más apagados a propósito.
        var secondary = palette == Palette.Dark ? 3 : 4.5;
        Check(palette.Ink, palette.Top, 4.5, "texto en el cielo");
        Check(palette.Ink, palette.Bottom, 3, "letra grande en el cielo");
        Check(palette.Soft, palette.Top, 3, "fecha en el cielo");
        foreach (var ground in new[] { palette.Surface, palette.Card })
        {
            Check(palette.Ink, ground, 4.5, "texto");
            Check(palette.Muted, ground, secondary, "texto secundario");
            Check(palette.Accent, ground, 4.5, "elegido");
        }

        void Check(Color ink, Color ground, double minimum, string what) =>
            Assert.True(Contrast(ink, ground) >= minimum, $"{palette.Name}: {what}, {Contrast(ink, ground):0.0}");
    });

    /// <summary>Se empieza justo encima del botón de la ciudad, que es donde cae el dedo.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Swipe_down_over_a_button_opens_the_panel_and_does_not_press_it(bool finger) => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples) { UsesFinger = finger };
        screen.Weather.Set(new WeatherReport(12, Sky.PartlyCloudy, true, screen.Time.Now));
        var sky = screen.Sky;
        screen.Drag(400, 50, 400, 250, release: false);
        await screen.Capture("panel-bajando");
        Assert.False(sky.IsMoving);

        screen.Drag(400, 50, 400, 400);
        Assert.True(screen.Clock.IsPanelOpen);
        Assert.IsType<HomeViewModel>(screen.Clock.Page);
        await screen.Capture("panel");

        screen.Drag(400, 440, 400, 100);
        Assert.False(screen.Clock.IsPanelOpen);
        Assert.True(sky.IsMoving);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Brightness_bar_adjusts_the_automatic_and_keeps_it(bool finger) => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, []) { UsesFinger = finger };
        screen.OpenPanel();
        Assert.True(screen.Clock.Panel.IsAutomatic);
        var bar = screen.Center(screen.Find<LevelSlider>());

        // En diagonal y hacia arriba: aun así manda la barra, y ni se cierra el panel ni cambia la página.
        screen.Drag(bar.X, bar.Y, 100, bar.Y - 60);
        Assert.True(screen.Clock.Panel.IsAutomatic);
        var chosen = screen.Hardware.Brightness;
        Assert.InRange(chosen, 0.05, 0.2);
        Assert.True(screen.Clock.IsPanelOpen);

        // Sin él se queda como estaba, y al volver a ponerlo se olvida lo que se había bajado.
        screen.TapText("Auto");
        Assert.False(screen.Clock.Panel.IsAutomatic);
        Assert.Equal(chosen, screen.Hardware.Brightness, 0.001);
        screen.TapText("Auto");
        Assert.True(screen.Clock.Panel.IsAutomatic);
        Assert.True(screen.Hardware.Brightness > 0.8);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Alarm_wins_over_a_panel_being_pulled_down(bool finger) => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2027, 1, 4, 7, 29), 60, Samples) { UsesFinger = finger };
        screen.Drag(400, 60, 400, 400, release: false);
        screen.Time.Now += TimeSpan.FromMinutes(1);
        screen.Clock.Refresh();
        screen.Release();
        Assert.IsType<RingingViewModel>(screen.Clock.Page);
        Assert.False(screen.Clock.IsPanelOpen);
        screen.TapText("Parar");
        Assert.IsType<HomeViewModel>(screen.Clock.Page);
        return Task.CompletedTask;
    });

    /// <summary>Las demás pruebas van sin deslizamientos; aquí se mira que con ellos también se llegue.</summary>
    [Fact]
    public Task Things_slide_to_their_place() => Run(() =>
    {
        Glide.IsEnabled = true;
        try
        {
            var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
            screen.Drag(400, 60, 400, 260);
            var sheet = screen.Find<Perihelio.UI.Views.PanelView>();
            Assert.True(screen.Clock.IsPanelOpen);
            Assert.True(screen.Center(sheet).Y < 239, "Ya estaba abajo: no se ha deslizado.");
            screen.Settle(() => Math.Abs(screen.Center(sheet).Y - 240) < 0.01);

            screen.Drag(400, 440, 400, 100);
            screen.Settle(() => !sheet.IsVisible);

            screen.Drag(300, 250, 600, 250);
            var list = screen.Find<Perihelio.UI.Views.AlarmListView>();
            screen.Settle(() => Math.Abs(screen.Center(list).X - 400) < 0.01);

            // La rueda se guarda ya en el número en el que se va a parar.
            screen.TapText("Nueva");
            var wheel = screen.Find<NumberWheel>();
            var center = screen.Center(wheel);
            screen.Drag(center.X, center.Y, center.X, center.Y - 100);
            Assert.Equal(((AlarmEditViewModel)screen.Clock.Page).Hour, wheel.Value);
            Assert.Equal(14, wheel.Value);
        }
        finally
        {
            Glide.IsEnabled = false;
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// Cada cambio, con movimiento y sin él: tiene que verse algo por el camino y acabar en los mismos píxeles.
    /// Los fotogramas de en medio quedan en «capturas» como «tira-…».
    /// </summary>
    [Fact]
    public Task Changes_move_and_end_exactly_where_they_would_without_moving() => Run(() =>
    {
        (string Name, Action<Screen> Do)[] steps =
        [
            ("pagina", screen => screen.Drag(600, 250, 300, 250)),
            ("emisora", screen => screen.TapText("LOS40")),
            ("corazon", screen => Tap(screen, "Favorita")),
            ("pestaña", screen => screen.TapText("Hablada")),
            ("pestaña-vuelve", screen => screen.TapText("Favoritas")),
            ("apagar", screen => screen.TapText("Apagar")),
            ("zona", screen => screen.TapText("Por zonas")),
            ("dentro-de-zona", screen => screen.TapText("Aragón")),
            ("apagar-mas-tarde", screen => screen.TapText("Apagar más tarde")),
            ("elegida", screen => screen.TapText("30 min")),
            ("quitar-corazon", screen => Tap(screen, "Favorita")),
            ("panel", screen => screen.Drag(400, 10, 400, 420)),
            ("noche", screen => screen.TapText("Noche")),
            ("radio-off", screen => screen.TapText("Radio on")),
            ("ajustes", screen => screen.TapText("Ajustes")),
            ("interruptor", screen => Tap(screen, "Brillo automático")),
        ];
        var still = Start();
        var costs = new List<string>();
        try
        {
            Glide.IsEnabled = true;
            var moving = Start();
            foreach (var (name, act) in steps)
            {
                Glide.IsEnabled = false;
                act(still);
                using var end = still.Frame();
                Glide.IsEnabled = true;
                act(moving);
                var watch = Stopwatch.StartNew();
                var frames = new List<(double At, double Cost, WriteableBitmap Image)>();
                while (watch.ElapsedMilliseconds < 900)
                {
                    var began = watch.Elapsed.TotalMilliseconds;
                    var image = moving.Frame();
                    frames.Add((began, watch.Elapsed.TotalMilliseconds - began, image));
                    Thread.Sleep(10);
                }

                foreach (var at in new[] { 60, 120, 200 })
                {
                    frames.First(frame => frame.At >= at).Image.Save(
                        Path.Combine(Captures, $"tira-{name}-{at}.png"), new PngBitmapEncoderOptions());
                }

                end.Save(Path.Combine(Captures, "tira-final-quieta.png"), new PngBitmapEncoderOptions());
                frames[^1].Image.Save(Path.Combine(Captures, "tira-final-movida.png"), new PngBitmapEncoderOptions());
                costs.Add($"{name}\t" + string.Join(' ', frames.Take(30).Select(frame => $"{frame.Cost:0}")));
                Assert.True(frames.Any(frame => Differences(frame.Image, end) > 20), $"{name}: no se ha movido.");
                // Algún punto del borde de un icono queda distinto al volver a dibujar solo un trozo de la pantalla.
                Assert.True(Differences(frames[^1].Image, end) <= 10, $"{name}: no acaba igual que sin movimiento.");
                frames.ForEach(frame => frame.Image.Dispose());
            }
        }
        finally
        {
            Glide.IsEnabled = false;
            File.WriteAllLines(Path.Combine(Captures, "coste-movimientos.txt"), costs);
        }

        return Task.CompletedTask;

        static Screen Start() => new(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);

        static void Tap(Screen screen, string name)
        {
            var place = screen.Center(screen.Find<Button>(name));
            screen.Tap(place.X, place.Y);
        }
    });

    [Fact]
    public Task Without_light_sensor_brightness_is_manual_and_night_goes_by_the_clock() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 22, 59), null, []);
        Assert.False(screen.Clock.Panel.HasSensor);
        Assert.Equal(0.8, screen.Hardware.Brightness);
        Assert.NotEqual(Palette.Dark, screen.Clock.Palette);

        screen.Time.Now += TimeSpan.FromMinutes(1);
        screen.Clock.Refresh();
        Assert.Equal(Palette.Dark, screen.Clock.Palette);
        Assert.Equal(0.15, screen.Hardware.Brightness);
        screen.OpenPanel();
        await screen.Capture("panel-noche-sin-sensor");

        // El brillo que se ponga de noche no cambia el de día.
        var bar = screen.Center(screen.Find<LevelSlider>());
        screen.Tap(bar.X, bar.Y);
        Assert.Equal(0.1, screen.Hardware.Brightness);
        Assert.Equal((0.8, 0.1), (screen.Preferences.Current.Brightness, screen.Preferences.Current.NightBrightness));

        // Con la barra llena no pasa del máximo de la noche.
        screen.Tap(bar.X + 363, bar.Y);
        Assert.Equal(0.2, screen.Hardware.Brightness);
        await screen.Capture("panel-noche-maximo");
        screen.Preferences.Change(settings => settings with { NightMaximum = 0.1 });
        screen.Clock.Refresh();
        Assert.Equal(0.1, screen.Hardware.Brightness);

        // Quitarlo a mano vale para esta noche; a la siguiente vuelve solo.
        screen.TapText("Noche");
        Assert.NotEqual(Palette.Dark, screen.Clock.Palette);
        Assert.Equal(0.8, screen.Hardware.Brightness);
        screen.Time.Now += TimeSpan.FromHours(9);
        screen.Clock.Refresh();
        Assert.Equal(0.8, screen.Hardware.Brightness);
        screen.Time.Now += TimeSpan.FromHours(16);
        screen.Clock.Refresh();
        Assert.Equal(Palette.Dark, screen.Clock.Palette);
        Assert.Equal(0.1, screen.Hardware.Brightness);

        // Y por la mañana, sin tocar nada, el de día.
        screen.Time.Now += TimeSpan.FromHours(8);
        screen.Clock.Refresh();
        Assert.Equal(0.8, screen.Hardware.Brightness);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Sideways_goes_to_the_radio_and_to_the_alarms(bool finger) => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples) { UsesFinger = finger };
        screen.Drag(600, 250, 300, 250);
        Assert.IsType<RadioViewModel>(screen.Clock.Page);
        screen.Drag(300, 250, 600, 250);
        Assert.IsType<HomeViewModel>(screen.Clock.Page);
        screen.Drag(300, 250, 600, 250);
        Assert.IsType<AlarmListViewModel>(screen.Clock.Page);
        screen.Drag(600, 250, 300, 250);
        Assert.IsType<HomeViewModel>(screen.Clock.Page);

        // Un movimiento corto no llega a nada.
        screen.Drag(400, 250, 350, 250);
        Assert.IsType<HomeViewModel>(screen.Clock.Page);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Lists_can_be_dragged_without_pressing_a_row(bool finger) => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples) { UsesFinger = finger };
        screen.TapText("Elige ciudad");
        await screen.Capture("ciudades");
        screen.Drag(300, 400, 300, 150);
        Assert.IsType<CityListViewModel>(screen.Clock.Page);
        Assert.Null(screen.Weather.City);
        Assert.InRange(screen.Find<ScrollViewer>().Offset.Y, 200, 251);
    });

    [Fact]
    public Task Radio_plays_shows_itself_and_remembers() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        screen.Weather.Set(new WeatherReport(12, Sky.PartlyCloudy, true, screen.Time.Now));
        screen.Drag(600, 250, 300, 250);
        await screen.Capture("radio-vacia");
        screen.TapText("Rock FM");
        Assert.Equal("Rock FM", screen.Radio.Station?.Name);
        Assert.Contains("Conectando…", screen.Texts());
        screen.Radio.Become(RadioState.Playing);
        await screen.Capture("radio");
        Assert.Contains("En directo", screen.Texts());

        // Apagarse sola: dice a qué hora sería cada opción y, una vez puesto, cuánto queda.
        screen.TapText("Apagar más tarde");
        await screen.Capture("radio-apagar-sola");
        Assert.Contains("a las 13:10", screen.Texts());
        screen.TapText("30 min");
        Assert.Contains("Se apaga a las 13:10", screen.Texts());
        screen.TapText("Se apaga a las 13:10");
        screen.TapText("No apagarla");
        Assert.Contains("Apagar más tarde", screen.Texts());
        screen.TapText("Apagar más tarde");
        screen.TapText("15 min");
        await screen.Capture("radio-se-apaga-en");
        screen.TapText("Hablada");
        await screen.Capture("radio-hablada");
        Assert.Contains("Cadena SER", screen.Texts());

        screen.Drag(300, 250, 600, 250);
        await screen.Capture("hora-con-radio");
        Assert.Contains("Rock FM", screen.Texts());

        screen.Time.Now += TimeSpan.FromMinutes(16);
        screen.Clock.Refresh();
        Assert.Equal(RadioState.Stopped, screen.Radio.State);
        Assert.Equal("Rock FM", screen.Preferences.Current.LastStation);

        screen.Radio.Play(Station.Find("Radio 3")!);
        screen.Radio.Become(RadioState.Failed, "No se puede conectar");
        screen.Drag(600, 250, 300, 250);
        await screen.Capture("radio-fallo");
        Assert.Contains("No se puede conectar", screen.Texts());
    });

    [Fact]
    public Task Sleep_timer_turns_on_a_radio_that_was_off() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 23, 40), 300, Samples);
        screen.Preferences.Change(settings => settings with { LastStation = "Radio 3" });
        screen.Drag(600, 250, 300, 250);
        screen.TapText("Apagar más tarde");
        Assert.Contains("a las 0:25", screen.Texts());
        screen.TapText("45 min");
        Assert.Equal((RadioState.Connecting, "Radio 3"), (screen.Radio.State, screen.Radio.Station?.Name));
        Assert.Contains("Se apaga a las 0:25", screen.Texts());

        // El gesto de volver cierra primero lo que se estaba eligiendo.
        screen.TapText("Se apaga a las 0:25");
        screen.Drag(300, 150, 600, 150);
        Assert.False(Assert.IsType<RadioViewModel>(screen.Clock.Page).IsChoosingSleep);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Local_stations_are_found_by_area() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        screen.Weather.Set(new WeatherReport(12, Sky.PartlyCloudy, true, screen.Time.Now));
        screen.Drag(600, 250, 300, 250);
        screen.TapText("Por zonas");
        await screen.Capture("radio-zonas");
        screen.TapText("Andalucía");
        await screen.Capture("radio-zona");
        screen.TapText("Canal Sur Radio");
        Assert.Contains("Autonómica · Andalucía", screen.Texts());

        // Solo se crean las filas que caben, y otra lista empieza por arriba.
        screen.Drag(600, 400, 600, 150);
        Assert.InRange(screen.Texts().Count(), 10, 60);
        Assert.InRange(screen.Find<ScrollViewer>().Offset.Y, 200, 251);

        // Volver lleva a las zonas y, otra vez, a la hora.
        screen.Drag(300, 150, 600, 150);
        Assert.Contains("Aragón", screen.Texts());
        Assert.Equal(0, screen.Find<ScrollViewer>().Offset.Y);
        screen.Drag(300, 150, 600, 150);
        Assert.IsType<HomeViewModel>(screen.Clock.Page);

        // Al volver a entrar se abre donde está la que suena.
        screen.Drag(600, 250, 300, 250);
        Assert.Contains("Canal Fiesta", screen.Texts());
    });

    [Fact]
    public Task A_station_can_be_searched_by_name() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        screen.Weather.Set(new WeatherReport(12, Sky.PartlyCloudy, true, screen.Time.Now));
        screen.Drag(600, 250, 300, 250);
        var search = screen.Center(screen.Find<Button>("Buscar una emisora"));
        screen.Tap(search.X, search.Y);
        await screen.Capture("radio-buscar-vacio");
        foreach (var letter in "COPE")
        {
            screen.TapText(letter.ToString());
        }

        await screen.Capture("radio-buscar");
        screen.TapText("espacio");
        foreach (var letter in "CORD")
        {
            screen.TapText(letter.ToString());
        }

        screen.TapText("COPE Córdoba");
        Assert.Equal("COPE Córdoba", screen.Radio.Station?.Name);
        Assert.IsType<RadioViewModel>(screen.Clock.Page);
        await screen.Capture("radio-encontrada");
    });

    [Fact]
    public Task Panel_turns_the_radio_on_and_off() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        screen.Weather.Set(new WeatherReport(12, Sky.PartlyCloudy, true, screen.Time.Now));
        screen.Preferences.Change(settings => settings with { LastStation = "Rock FM" });
        screen.OpenPanel();
        await screen.Capture("panel-radio-off");
        screen.TapText("Radio off");
        Assert.Equal("Rock FM", screen.Radio.Station?.Name);
        screen.Radio.Become(RadioState.Playing);
        await screen.Capture("panel-radio-on");
        screen.TapText("Radio on");
        Assert.Equal(RadioState.Stopped, screen.Radio.State);
        Assert.Contains("Radio off", screen.Texts());

        // Sin ninguna elegida todavía, lleva a elegirla.
        screen.Preferences.Change(settings => settings with { LastStation = null });
        screen.Radio.Forget();
        screen.TapText("Radio off");
        Assert.IsType<RadioViewModel>(screen.Clock.Page);
        Assert.False(screen.Clock.Panel.IsRadioOn);
    });

    [Fact]
    public Task Night_never_gets_brighter_than_its_maximum() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        Assert.InRange(screen.Hardware.Brightness, 0.3, 1);

        // Con brillo automático y la habitación encendida, la casilla de noche también manda.
        screen.OpenPanel();
        screen.TapText("Noche");
        Assert.True(screen.Clock.Panel.IsAutomatic);
        Assert.Equal(0.15, screen.Hardware.Brightness);
        screen.Clock.Panel.Brightness = 1;
        Assert.Equal(0.2, screen.Hardware.Brightness);
        screen.TapText("Noche");
        Assert.InRange(screen.Hardware.Brightness, 0.3, 1);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Alarm_silences_the_radio_and_has_its_own_volume() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2027, 1, 4, 7, 29), 60, Samples);
        screen.Preferences.Change(settings => settings with { Volume = 0 });
        screen.Radio.Play(Station.All[0]);
        screen.OpenPanel();
        screen.Time.Now += TimeSpan.FromMinutes(1);
        screen.Clock.Refresh();
        Assert.IsType<RingingViewModel>(screen.Clock.Page);
        Assert.False(screen.Clock.IsPanelOpen);
        Assert.Equal(RadioState.Stopped, screen.Radio.State);
        Assert.True(screen.Hardware.IsAlarmSoundOn);
        Assert.Equal(0.7, screen.Hardware.AlarmVolume);

        // Con la alarma sonando, deslizar no la esconde.
        screen.Drag(400, 60, 400, 420);
        screen.Drag(600, 150, 200, 150);
        Assert.IsType<RingingViewModel>(screen.Clock.Page);
        Assert.False(screen.Clock.IsPanelOpen);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Alarm_sound_is_chosen_and_heard() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 12, []);
        screen.Preferences.Change(settings => settings with { Favorites = ["LOS40", "Kiss FM"] });
        screen.OpenAlarms();
        screen.TapText("Nueva");
        screen.TapText("L");
        screen.TapText("Marimba");
        await screen.Capture("alarma-sonidos");
        Assert.False(screen.Hardware.IsAlarmSoundOn);
        screen.TapText("Arpa");
        Assert.True(screen.Hardware.IsAlarmSoundOn);
        Assert.Equal("Arpa", screen.Hardware.Tone!.Name);
        screen.Drag(400, 400, 400, 120);
        screen.TapText("Kiss FM");
        await screen.Capture("alarma-sonidos-radio");

        // Al volver se calla, y lo que ya se había puesto en la alarma sigue ahí.
        ((AlarmSoundViewModel)screen.Clock.Page).BackCommand.Execute(null);
        Assert.False(screen.Hardware.IsAlarmSoundOn);
        await screen.Capture("alarma-con-radio");
        screen.TapText("Guardar");
        var alarm = Assert.Single(screen.Engine.Alarms);
        Assert.Equal(("Arpa", "Kiss FM", WeekDays.Monday), (alarm.Tone, alarm.Station, alarm.Days));
        await screen.Capture("alarmas-con-radio");

        // Otra emisora, buscándola.
        screen.TapText("13:00");
        screen.TapText("Kiss FM");
        ((AlarmSoundViewModel)screen.Clock.Page).SearchCommand.Execute(null);
        foreach (var letter in "ROCK FM")
        {
            ((StationSearchViewModel)screen.Clock.Page).PressCommand.Execute(letter.ToString());
        }

        ((StationSearchViewModel)screen.Clock.Page).Found[0].Play.Execute(null);
        Assert.Contains(((AlarmSoundViewModel)screen.Clock.Page).Stations, row => row.IsChosen && row.Name == "Rock FM");
    });

    [Theory]
    [InlineData("connects")]
    [InlineData("hangs")]
    [InlineData("fails")]
    [InlineData("drops")]
    public Task Radio_alarm_always_ends_up_sounding(string what) => Run(async () =>
    {
        var alarm = Make.Alarm(7, 30) with { Tone = "Arpa", Station = "LOS40" };
        var screen = new Screen(ManualTime.At(2027, 1, 4, 7, 29), 12, [alarm]);
        screen.Preferences.Change(settings => settings with { Volume = 0 });
        screen.Time.Now += TimeSpan.FromMinutes(1);
        screen.Clock.Refresh();
        Assert.Equal((RadioState.Connecting, "LOS40"), (screen.Radio.State, screen.Radio.Station!.Name));
        Assert.False(screen.Hardware.IsAlarmSoundOn);

        switch (what)
        {
            case "connects":
                screen.Radio.Become(RadioState.Playing);
                Wait(25);
                await screen.Capture("sonando-radio");
                Assert.False(screen.Hardware.IsAlarmSoundOn);
                Assert.Equal(0.7, screen.Radio.Volume, 0.001);
                break;
            case "hangs":
                Wait(13);
                break;
            case "fails":
                screen.Radio.Become(RadioState.Failed, "No se puede conectar");
                break;
            case "drops":
                screen.Radio.Become(RadioState.Playing);
                Wait(60);
                screen.Radio.Become(RadioState.Connecting);
                Wait(5);
                Assert.False(screen.Hardware.IsAlarmSoundOn);
                Wait(8);
                break;
        }

        if (what != "connects")
        {
            await screen.Capture("sonando-sin-radio");
            Assert.True(screen.Hardware.IsAlarmSoundOn);
            Assert.Equal(("Arpa", RadioState.Stopped), (screen.Hardware.Tone!.Name, screen.Radio.State));
        }

        // Pospuesta se calla todo, y luego vuelve a intentarlo con la radio.
        screen.Hardware.Press(HardwareButton.VolumeUp);
        Assert.False(screen.Hardware.IsAlarmSoundOn);
        Assert.Equal((RadioState.Stopped, 0), (screen.Radio.State, screen.Radio.Volume));
        screen.Time.Now += AlarmEngine.SnoozeLength;
        screen.Clock.Refresh();
        Assert.Equal(RadioState.Connecting, screen.Radio.State);
        screen.Hardware.Press(HardwareButton.Mute);
        Assert.Equal(RadioState.Stopped, screen.Radio.State);

        void Wait(int seconds)
        {
            for (var second = 0; second < seconds; second++)
            {
                screen.Time.Now += TimeSpan.FromSeconds(1);
                screen.Clock.Refresh();
            }
        }
    });

    [Fact]
    public Task Wifi_is_chosen_and_its_password_typed() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2027, 1, 2, 12, 40), 12, []);
        screen.OpenPanel();
        screen.TapText("Ajustes");
        ((SettingsViewModel)screen.Clock.Page).OpenWifiCommand.Execute(null);
        await screen.Capture("wifi-apagado");

        screen.Wifi.Become(WifiState.Disconnected, null);
        screen.Wifi.Find(
            new("Casa de Ana", 3, WifiLock.Password), new("Vecinos del 3.º", 2, WifiLock.Password), new("Cafetería", 1, WifiLock.Open),
            new("Oficina", 0, WifiLock.Unsupported));
        await screen.Capture("wifi");
        screen.TapText("Oficina");
        Assert.IsType<WifiViewModel>(screen.Clock.Page);

        screen.TapText("Casa de Ana");
        screen.TapText("a");
        TapKey("Mayúsculas");
        await screen.Capture("wifi-mayusculas");
        screen.TapText("B");
        screen.TapText("c");
        TapKey("Signos");
        await screen.Capture("wifi-signos");
        screen.TapText("#");
        screen.TapText("_");
        TapKey("Letras");
        screen.TapText("1");
        TapKey("Espacio");
        screen.TapText("z");
        screen.TapText("z");
        TapKey("Borrar");

        // Dos toques seguidos las dejan puestas, y otro las quita.
        TapKey("Mayúsculas");
        TapKey("Mayúsculas");
        screen.TapText("X");
        screen.TapText("Y");
        await screen.Capture("wifi-bloqueo");
        TapKey("Mayúsculas");
        screen.TapText("w");
        await screen.Capture("wifi-contrasena");
        screen.TapText("Conectar");
        Assert.Equal(("Casa de Ana", "aBc#_1 zXYw"), screen.Wifi.Asked);

        Assert.Contains("Conectando…", screen.Texts());
        screen.Wifi.Become(WifiState.WrongPassword, "Casa de Ana");
        Assert.Contains("Contraseña incorrecta", screen.Texts());
        screen.Wifi.Become(WifiState.Connected, "Casa de Ana");
        await screen.Capture("wifi-conectado");
        screen.TapText("Olvidar");
        Assert.Equal(WifiState.Disconnected, screen.Wifi.State);

        // Sin contraseña conecta al tocarla.
        screen.TapText("Cafetería");
        Assert.Equal(("Cafetería", ""), screen.Wifi.Asked);

        void TapKey(string name)
        {
            var key = screen.Center(screen.Find<Button>(name));
            screen.Tap(key.X, key.Y);
        }
    });

    [Fact]
    public Task Volume_buttons_change_the_volume_and_show_it_for_a_moment() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        screen.Weather.Set(new WeatherReport(12, Sky.PartlyCloudy, true, screen.Time.Now));
        screen.Hardware.Press(HardwareButton.VolumeUp);
        Assert.Equal(0.45, screen.Radio.Volume);
        await screen.Capture("volumen");
        Assert.True(screen.Clock.IsVolumeShown);
        screen.Time.Now += TimeSpan.FromSeconds(3);
        screen.Clock.Refresh();
        Assert.False(screen.Clock.IsVolumeShown);
        return;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Settings_change_what_they_say(bool finger) => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples) { UsesFinger = finger };
        screen.OpenPanel();
        screen.TapText("Ajustes");
        Assert.False(screen.Clock.IsPanelOpen);
        await screen.Capture("ajustes");

        var knob = screen.Center(screen.Find<Avalonia.Controls.Primitives.ToggleButton>());
        screen.Tap(knob.X, knob.Y);
        Assert.False(screen.Preferences.Current.AutoBrightness);

        // La noche, por horas. Se baja empezando encima de un botón, que no se tiene que pulsar.
        var later = screen.Center(screen.Find<Button>("Empieza después"));
        screen.Drag(later.X, later.Y, later.X, later.Y - 230);
        Assert.Equal(new TimeOnly(23, 0), screen.Preferences.Current.NightFrom);
        await screen.Capture("ajustes-noche");
        foreach (var name in new[] { "Empieza después", "Empieza después", "Termina antes" })
        {
            var button = screen.Center(screen.Find<Button>(name));
            screen.Tap(button.X, button.Y);
        }

        Assert.Equal((new TimeOnly(0, 0), new TimeOnly(6, 30)), (screen.Preferences.Current.NightFrom, screen.Preferences.Current.NightUntil));
        Assert.Contains("00:00", screen.Texts());

        // Y encima de una barra, que no se tiene que mover.
        var bar = screen.Center(screen.Find<LevelSlider>("Brillo máximo de noche"));
        var offset = screen.Find<ScrollViewer>().Offset.Y;
        screen.Drag(bar.X, bar.Y, bar.X + 10, bar.Y - 200);
        Assert.True(screen.Find<ScrollViewer>().Offset.Y > offset + 150);
        Assert.Equal(0.2, screen.Preferences.Current.NightMaximum);
        bar = screen.Center(screen.Find<LevelSlider>("Brillo máximo de noche"));
        screen.Tap(bar.X, bar.Y);
        Assert.Equal(0.25, screen.Preferences.Current.NightMaximum);

        bar = screen.Center(screen.Find<LevelSlider>("Volumen de la alarma"));
        screen.Tap(bar.X, bar.Y);
        Assert.Equal(0.5, screen.Preferences.Current.AlarmVolume);
        screen.TapText("Probar");
        Assert.True(screen.Hardware.IsAlarmSoundOn);
        screen.Time.Now += TimeSpan.FromSeconds(7);
        screen.Clock.Refresh();
        Assert.False(screen.Hardware.IsAlarmSoundOn);
        Assert.Contains("Probar", screen.Texts());

        screen.Drag(300, 420, 300, 60);
        await screen.Capture("ajustes-abajo");
        screen.TapText("Acerca de");
        await screen.Capture("acerca-de");
        screen.Drag(300, 420, 300, 20);
        screen.Drag(300, 420, 300, 20);
        await screen.Capture("acerca-de-abajo");
        screen.Drag(300, 250, 600, 250);
        Assert.IsType<SettingsViewModel>(screen.Clock.Page);
    });

    /// <summary>El primer dibujo sale antes de que nadie avise a la pantalla. Sin fondo se vería la hora un momento.</summary>
    [Fact]
    public Task Logo_covers_the_clock_from_the_first_drawing() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        var unopened = new ClockScreen(screen.Clock);
        Assert.NotNull(unopened.FindControl<StartupView>("Startup")!.Background);
        return Task.CompletedTask;
    });

    /// <summary>El logo se dibuja y se va solo. Una alarma, o un toque, no lo esperan.</summary>
    [Theory]
    [InlineData(300, false)]
    [InlineData(0, false)]
    [InlineData(300, true)]
    public Task Logo_is_drawn_when_it_starts_and_leaves(double lux, bool isRinging) => Run(async () =>
    {
        Glide.IsEnabled = true;
        try
        {
            var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), lux, Samples);
            var logo = screen.Find<StartupView>();
            Assert.True(logo.IsVisible);
            if (isRinging)
            {
                screen.Engine.Ring();
                Assert.False(logo.IsVisible);
                return;
            }

            foreach (var milliseconds in new[] { 150, 250, 800 })
            {
                var clock = Stopwatch.StartNew();
                screen.Settle(() => clock.ElapsedMilliseconds > milliseconds);
                await screen.Capture($"logo-{(lux > 0 ? "dia" : "oscuras")}-{milliseconds}");
            }

            screen.Settle(() => !logo.IsVisible);
            Assert.IsType<HomeViewModel>(screen.Clock.Page);
        }
        finally
        {
            Glide.IsEnabled = false;
        }
    });

    [Fact]
    public Task Updates_say_when_there_is_nowhere_to_get_them_from() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        screen.Updater.Scenario = UpdateScenario.NoSource;
        screen.OpenPanel();
        screen.TapText("Ajustes");
        screen.Drag(300, 420, 300, 60);
        screen.Drag(300, 420, 300, 60);
        screen.TapText("Actualizaciones");
        await screen.Capture("actualizaciones");
        Assert.Contains("Sin configurar", screen.Texts());
        Assert.DoesNotContain("Al día", screen.Texts());
    });

    [Fact]
    public Task Updates_are_found_downloaded_and_installed() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        var restarts = 0;
        screen.Updater.RestartNeeded += (_, _) => restarts++;
        screen.Clock.ShowUpdates();
        await screen.Capture("actualizaciones-buscar");
        screen.TapText("Buscar");
        Assert.Contains("Buscando…", screen.Texts());
        screen.Settle(() => screen.Updater.State == UpdateState.Available);
        await screen.Capture("actualizaciones-lista");
        Assert.Contains($"Versión {AppVersion.Current} lista", screen.Texts());
        Assert.NotEmpty(screen.Updater.News);
        Assert.All(screen.Updater.News, line => Assert.Contains(line, screen.Texts()));
        screen.Drag(300, 290, 300, 200);
        var list = screen.Find<ScrollViewer>();
        Assert.Equal(list.Extent.Height > list.Viewport.Height, list.Offset.Y > 0);
        await screen.Capture("actualizaciones-lista-abajo");

        screen.TapText("Instalar");
        screen.Settle(() => screen.Updater.Progress > 0.4);
        await screen.Capture("actualizaciones-bajando");
        Assert.Contains(screen.Texts(), text => text?.StartsWith("Descargando", StringComparison.Ordinal) == true);
        screen.Settle(() => screen.Updater.State == UpdateState.Installed);
        await screen.Capture("actualizaciones-reiniciar");
        Assert.Contains("Lista para reiniciar", screen.Texts());
        screen.Clock.Refresh();
        Assert.Equal(1, restarts);
        screen.Clock.ShowUpdates();
        Assert.Contains($"Tienes la {AppVersion.Current}", screen.Texts());
    });

    [Fact]
    public Task Restart_can_be_asked_for_with_the_radio_on_but_not_near_an_alarm() => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2027, 1, 4, 7, 10), 300, [Make.Alarm(7, 30, WeekDays.All)]);
        var restarts = 0;
        screen.Updater.RestartNeeded += (_, _) => restarts++;
        screen.Radio.Play(Station.All[0]);
        screen.Radio.Become(RadioState.Playing);
        screen.Clock.ShowUpdates();
        screen.TapText("Buscar");
        screen.Settle(() => screen.Updater.State == UpdateState.Available);
        screen.TapText("Instalar");
        screen.Settle(() => screen.Updater.State == UpdateState.Installed);
        screen.Clock.Refresh();
        await screen.Capture("actualizaciones-espera-radio");
        Assert.Equal(0, restarts);
        Assert.Contains("Reiniciar", screen.Texts());

        // A las 7:20 falta poco para la de las 7:30.
        screen.Time.Now += TimeSpan.FromMinutes(10);
        screen.Clock.Refresh();
        screen.Clock.ShowUpdates();
        await screen.Capture("actualizaciones-espera-alarma");
        Assert.Contains("Hay una alarma cerca. Se reinicia cuando pase.", screen.Texts());
        screen.TapText("Reiniciar");
        Assert.Equal(0, restarts);

        screen.Time.Now -= TimeSpan.FromMinutes(10);
        screen.Clock.Refresh();
        screen.TapText("Reiniciar");
        Assert.Equal((1, RadioState.Stopped), (restarts, screen.Radio.State));
    });

    [Theory]
    [InlineData(UpdateScenario.InstallFails, "No se ha podido instalar")]
    [InlineData(UpdateScenario.NoWifi, "No se ha podido buscar")]
    [InlineData(UpdateScenario.NotSigned, "No se ha podido buscar")]
    [InlineData(UpdateScenario.None, "Al día")]
    public Task Updates_that_do_not_go_through_keep_the_version(UpdateScenario scenario, string message) => Run(async () =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        screen.Updater.Scenario = scenario;
        var version = screen.Updater.Version;
        Assert.Equal(scenario == UpdateScenario.None, version == AppVersion.Current);
        screen.Clock.ShowUpdates();
        screen.TapText("Buscar");
        screen.Settle(() => screen.Updater.State != UpdateState.Checking);
        if (scenario == UpdateScenario.InstallFails)
        {
            screen.TapText("Instalar");
            screen.Settle(() => screen.Updater.State == UpdateState.InstallFailed);
        }

        await screen.Capture("actualizaciones-" + scenario);
        Assert.Contains(message, screen.Texts());
        Assert.Contains($"Tienes la {version}", screen.Texts());
        Assert.Contains("Buscar", screen.Texts());
    });

    [Theory]
    [InlineData(Sky.Cloudy)]
    [InlineData(Sky.Fog)]
    public Task Without_sun_the_sky_is_grey(Sky sky) => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 30, 10, 9), 300, []);
        screen.Weather.Set(new WeatherReport(12, sky, true, screen.Time.Now));
        foreach (var seconds in new[] { 0, 20, 45 })
        {
            screen.Sky.Seconds = seconds;
            using var frame = screen.Frame();
            foreach (var x in new[] { 30, 250, 500, 770 })
            {
                var color = Brightest(frame, new PixelRect(x, 400, 20, 20));
                Assert.InRange(Math.Max(color.R, Math.Max(color.G, color.B)) - Math.Min(color.R, Math.Min(color.G, color.B)), 0, 20);
            }
        }

        return Task.CompletedTask;
    });

    /// <summary>Un dedo cae al lado de los botones y se mueve un poco al pulsar.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Fingers_do_not_need_to_be_exact(bool finger) => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples) { UsesFinger = finger };
        screen.OpenAlarms();
        Assert.IsType<AlarmListViewModel>(screen.Clock.Page);

        // Entre el botón de volver y el borde de la pantalla.
        screen.Tap(16, 52);
        Assert.IsType<HomeViewModel>(screen.Clock.Page);

        // Rodando dos milímetros al pulsar.
        screen.Drag(745, 50, 727, 60);
        Assert.IsType<AlarmListViewModel>(screen.Clock.Page);

        // Junto a un interruptor.
        var wasOn = screen.Engine.Alarms[0].Enabled;
        var knob = screen.Find<ToggleButton>();
        var center = screen.Center(knob);
        screen.Tap(center.X + (knob.Bounds.Width / 2) + 15, center.Y);
        Assert.Equal(!wasOn, screen.Engine.Alarms[0].Enabled);

        // Lejos de todo, nada.
        screen.Tap(300, 52);
        Assert.IsType<AlarmListViewModel>(screen.Clock.Page);
        return Task.CompletedTask;
    });

    /// <summary>La pantalla tiene 9 píxeles por milímetro.</summary>
    [Fact]
    public Task Buttons_are_as_big_as_a_finger() => Run(() =>
    {
        var screen = new Screen(ManualTime.At(2026, 12, 31, 12, 40), 300, Samples);
        Action[] pages =
        [
            () => { },
            screen.OpenAlarms,
            () => screen.TapText("Nueva"),
            () => screen.Clock.ShowUpdates(),
        ];
        foreach (var open in pages)
        {
            open();
            foreach (var button in screen.FindAll<Button>())
            {
                Assert.True(button.Bounds.Height >= 72 && button.Bounds.Width >= 72, $"{screen.Clock.Page.GetType().Name}: {button.Bounds}");
            }
        }

        return Task.CompletedTask;
    });

    private static string Captures { get; } =
        Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "capturas")).FullName;

    private static Alarm[] Samples =>
    [
        Make.Alarm(7, 30, WeekDays.Weekdays),
        Make.Alarm(10, 0, WeekDays.Weekend),
        Make.Alarm(15, 45, WeekDays.Tuesday | WeekDays.Thursday, enabled: false),
    ];

    private Task Run(Func<Task> test) => fixture.Session.Dispatch(
        async () =>
        {
            try
            {
                await test();
                return true;
            }
            finally
            {
                Screen.CloseAll();
            }
        },
        CancellationToken.None);

    private static Task Save(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(Path.Combine(Captures, name + ".png"), new PngBitmapEncoderOptions());
        return Task.CompletedTask;
    }

    /// <summary>
    /// El sol y las nubes aclaran el cielo por encima de los colores de la paleta, así que se mide lo dibujado.
    /// Todo el texto de esta pantalla es grande, y para letra grande el mínimo es 3. Las gotas, los copos y
    /// las estrellas no cuentan: son más finos que las letras.
    /// </summary>
    [Fact]
    public Task Text_is_readable_over_sun_and_clouds() => Run(() =>
    {
        foreach (var sky in new[] { Sky.Clear, Sky.PartlyCloudy, Sky.Cloudy, Sky.Fog })
        {
            foreach (var isDay in new[] { true, false })
            {
                var palette = Palette.For(sky, isDay);
                var view = new SkyView { Width = 800, Height = 480, Scene = new Scene(sky, isDay, palette) };
                var window = new Window { Width = 800, Height = 480, Content = view };
                window.Show();
                foreach (var seconds in Enumerable.Range(0, 24).Select(i => i * 7))
                {
                    view.Seconds = seconds;
                    using var frame = window.CaptureRenderedFrame()!;
                    var brightest = Brightest(frame, new PixelRect(20, 20, 760, 440));
                    var contrast = Contrast(palette.Ink, brightest);
                    Assert.True(contrast >= 3, $"{palette.Name}, segundo {seconds}: {contrast:0.0} sobre {brightest}");
                }

                window.Close();
            }
        }

        return Task.CompletedTask;
    });

    /// <summary>Cuántos canales cambian de forma que se note: el suavizado de los bordes no cuenta.</summary>
    private static int Differences(WriteableBitmap one, WriteableBitmap other)
    {
        const int visible = 40;
        var (a, b) = (Bytes(one), Bytes(other));
        return Enumerable.Range(0, a.Length).Count(i => Math.Abs(a[i] - b[i]) > visible);

        static byte[] Bytes(WriteableBitmap image)
        {
            using var pixels = image.Lock();
            var bytes = new byte[pixels.RowBytes * pixels.Size.Height];
            Marshal.Copy(pixels.Address, bytes, 0, bytes.Length);
            return bytes;
        }
    }

    /// <summary>El color más claro que ocupa al menos 6 píxeles seguidos: así no cuenta una estrella suelta.</summary>
    private static Color Brightest(WriteableBitmap frame, PixelRect area)
    {
        const int wide = 6;
        using var pixels = frame.Lock();
        var isBgra = pixels.Format == PixelFormat.Bgra8888;
        var row = new byte[pixels.RowBytes];
        var brightest = Colors.Black;

        for (var y = area.Y; y < area.Bottom; y += 2)
        {
            Marshal.Copy(pixels.Address + (y * pixels.RowBytes), row, 0, row.Length);
            for (var x = area.X; x < area.Right; x += 2)
            {
                var (here, next) = (At(x), At(x + wide));
                var color = Luminance(here) < Luminance(next) ? here : next;
                if (Luminance(color) > Luminance(brightest))
                {
                    brightest = color;
                }
            }
        }

        return brightest;

        Color At(int x)
        {
            var (first, green, third) = (row[x * 4], row[(x * 4) + 1], row[(x * 4) + 2]);
            return isBgra ? Color.FromRgb(third, green, first) : Color.FromRgb(first, green, third);
        }
    }

    private static double Contrast(Color a, Color b)
    {
        var (light, dark) = (Luminance(a), Luminance(b));
        return (Math.Max(light, dark) + 0.05) / (Math.Min(light, dark) + 0.05);
    }

    private static double Luminance(Color color)
    {
        return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }

    private sealed class Screen
    {
        private static readonly List<Window> Open = [];
        private readonly Window _window;

        public Screen(ManualTime time, double? light, Alarm[] alarms)
        {
            Time = time;
            Hardware.Light = light;
            Engine = new AlarmEngine(time, new MemoryStore(alarms));
            Preferences = new Preferences(time, new MemorySettings());
            Clock = new ClockViewModel(new ClockParts(time, Engine, Hardware, Wifi, Weather, Radio, Preferences, Updater));
            _window = new Window { Width = 800, Height = 480, Content = new ClockScreen(Clock) };
            _window.Closed += (_, _) => Updater.Dispose();
            Open.Add(_window);
            _window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public ManualTime Time { get; }

        public SimulatedHardware Hardware { get; } = new();

        public FakeWeather Weather { get; } = new();

        public FakeRadio Radio { get; } = new();

        public FakeWifi Wifi { get; } = new();

        public SimulatedUpdater Updater { get; } = new(speed: 0.05);

        public Preferences Preferences { get; }

        public AlarmEngine Engine { get; }

        public SkyView Sky
        {
            get
            {
                Dispatcher.UIThread.RunJobs();
                return _window.GetVisualDescendants().OfType<SkyView>().Single();
            }
        }

        public ClockViewModel Clock { get; }

        public static void CloseAll()
        {
            Open.ForEach(window => window.Close());
            Open.Clear();
            Dispatcher.UIThread.RunJobs();
        }

        public Task Capture(string name) => Save(_window, name);

        public WriteableBitmap Frame()
        {
            Dispatcher.UIThread.RunJobs();
            return _window.CaptureRenderedFrame()!;
        }

        public IEnumerable<string?> Texts() => VisibleTexts().Select(block => block.Text);

        public void OpenAlarms() => Tap(745, 50);

        /// <summary>Dibuja fotogramas seguidos, moviendo el cielo en cada uno.</summary>
        public void Render(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                Sky.Seconds += 0.05;
                _window.CaptureRenderedFrame()?.Dispose();
            }
        }

        public void TapText(string text)
        {
            // De las listas largas solo existen las filas que se ven: se baja hasta que aparece.
            while (VisibleTexts().All(block => block.Text != text)
                && _window.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault(list => list.IsEffectivelyVisible) is { } list
                && list.Offset.Y < list.Extent.Height - list.Viewport.Height)
            {
                list.Offset += new Vector(0, list.Viewport.Height / 2);
                Dispatcher.UIThread.RunJobs();
            }

            var block = Assert.Single(VisibleTexts(), block => block.Text == text);

            // Lo que queda más abajo en una lista se toca después de bajar hasta ello.
            block.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            var center = Center(block);
            Tap(center.X, center.Y);
        }

        /// <summary>Con el dedo, como en el reloj, o con el ratón, como en el simulador.</summary>
        public bool UsesFinger { get; init; }

        private Action? _release;

        public void Tap(double x, double y) => Drag(x, y, x, y);

        /// <summary>Arrastra pasando por el medio y se para antes de soltar, para que no cuente como un impulso.</summary>
        public void Drag(double fromX, double fromY, double toX, double toY, bool release = true)
        {
            var from = new Point(fromX, fromY);
            var to = new Point(toX, toY);
            var finger = UsesFinger ? _window.TouchBegin(from) : null;
            _release = () =>
            {
                if (finger is null)
                {
                    _window.MouseUp(to, MouseButton.Left);
                }
                else
                {
                    _window.TouchEnd(finger, to);
                }

                Dispatcher.UIThread.RunJobs();
            };
            if (finger is null)
            {
                _window.MouseDown(from, MouseButton.Left);
            }

            for (var i = 1; i <= 8 && from != to; i++)
            {
                var point = from + ((to - from) * i / 8);
                if (finger is null)
                {
                    _window.MouseMove(point);
                }
                else
                {
                    _window.TouchMove(finger, point);
                }
            }

            if (release)
            {
                if (from != to)
                {
                    Thread.Sleep(100);
                }

                Release();
            }

            Dispatcher.UIThread.RunJobs();
        }

        /// <summary>Levanta el dedo que se dejó puesto.</summary>
        public void Release() => _release?.Invoke();

        /// <summary>Deja pasar fotogramas hasta que se cumple.</summary>
        public void Settle(Func<bool> arrived) => Assert.True(SpinWait.SpinUntil(
            () =>
            {
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                return arrived();
            },
            TimeSpan.FromSeconds(5)));

        public void OpenPanel() => Drag(400, 60, 400, 420);

        /// <param name="name">Su nombre de accesibilidad; sin él, el primero que se vea.</param>
        public T Find<T>(string? name = null)
            where T : Visual
        {
            Dispatcher.UIThread.RunJobs();
            return _window.GetVisualDescendants().OfType<T>().First(visual =>
                visual.IsEffectivelyVisible && (name is null || AutomationProperties.GetName(visual) == name));
        }

        public IEnumerable<T> FindAll<T>()
            where T : Visual
        {
            Dispatcher.UIThread.RunJobs();
            return _window.GetVisualDescendants().OfType<T>().Where(visual => visual.IsEffectivelyVisible);
        }

        /// <summary>El centro de un control en la pantalla.</summary>
        public Point Center(Visual visual) =>
            visual.TranslatePoint(new Point(visual.Bounds.Width / 2, visual.Bounds.Height / 2), _window)!.Value;

        private IEnumerable<TextBlock> VisibleTexts()
        {
            Dispatcher.UIThread.RunJobs();
            return _window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible);
        }
    }
}
