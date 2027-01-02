using Perihelio.Core.Audio;
using Perihelio.Core.Hardware;
using Perihelio.Core.Settings;

namespace Perihelio.Tests;

public sealed class LightTests
{
    private readonly RoomLight _room = new();
    private TimeSpan _now;

    /// <summary>Una mano, los faros de un coche: si no dura, como si nada.</summary>
    [Fact]
    public void A_change_that_does_not_last_is_ignored()
    {
        For(20, 6);
        var still = _room.Brightness;
        foreach (var moment in new[] { 1, 26, 1 })
        {
            For(3, moment);
            Assert.Equal(still, _room.Brightness);
            For(1, 6);
            Assert.Equal(still, _room.Brightness);
        }
    }

    /// <summary>Lo que pasó en el reloj de verdad: con poca luz el sensor baila entre dos números y la pantalla no paraba de cambiar.</summary>
    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 4)]
    [InlineData(4, 6)]
    public void The_same_light_does_not_flicker(int low, int high)
    {
        For(20, low);
        For(20, high);
        var still = _room.Brightness;
        for (var i = 0; i < 100; i++)
        {
            For(1 + (i % 4), low);
            For(1 + (i % 3), high);
            Assert.Equal(still, _room.Brightness, 0.001);
        }
    }

    [Fact]
    public void A_lamp_is_followed_little_by_little_until_the_end()
    {
        For(1, 6);
        var dim = _room.Brightness;
        Assert.InRange(dim, 0.4, 0.55);
        For(4, 26);
        Assert.Equal(dim, _room.Brightness);
        For(1, 26);
        Assert.InRange(_room.Brightness, dim + 0.05, 0.85);
        For(30, 26);
        Assert.InRange(_room.Brightness, 0.93, 1);
    }

    /// <summary>Lo que pasó en el reloj de verdad: con esta tarde se quedó clavado en el mismo brillo más de diez minutos.</summary>
    [Fact]
    public void A_whole_afternoon_is_followed()
    {
        For(60, 9);
        var before = _room.Brightness;
        For(60, 6);
        Assert.True(before - _room.Brightness > 0.15, $"de {before} a {_room.Brightness}");
        For(60, 9);
        Assert.Equal(before, _room.Brightness, 0.02);
    }

    /// <summary>Subir la barra una vez no puede dejarlo a tope para siempre, pero mientras no cambie la luz se respeta.</summary>
    [Fact]
    public void What_the_bar_says_lasts_until_the_light_changes()
    {
        var time = ManualTime.At(2027, 1, 2, 12, 0);
        var hardware = new Clock { Light = 6 };
        var light = new ScreenLight(time, hardware, new Preferences(time, new MemorySettings()));
        Pass(60);
        var usual = light.Brightness;
        light.SetBrightness(1);
        Pass(120);
        Assert.Equal(1, light.Brightness);

        hardware.Light = 13;
        Pass(60);
        hardware.Light = 6;
        Pass(60);
        Assert.InRange(light.Brightness, usual + 0.1, usual + 0.3);

        void Pass(int seconds)
        {
            for (var second = 0; second < seconds; second++)
            {
                time.Now += TimeSpan.FromSeconds(1);
                light.Tick();
            }
        }
    }

    /// <summary>Acaba al levantarse, sea cuando sea: el despertador puede estar en el móvil.</summary>
    [Fact]
    public void Night_ends_with_the_light_from_its_hour_on()
    {
        var time = ManualTime.At(2027, 1, 2, 22, 0);
        var hardware = new Clock { Light = 1 };
        var light = new ScreenLight(time, hardware, new Preferences(time, new MemorySettings()));
        Pass(5 * 3600);
        Assert.True(light.IsNight);

        // A las tres se enciende la luz para ir al baño.
        hardware.Light = 13;
        Pass(300);
        Assert.True(light.IsNight);

        // A las siete y media sigue a oscuras, y un destello no es levantarse.
        hardware.Light = 1;
        Pass((4 * 3600) + 1800);
        hardware.Light = 13;
        Pass(2);
        hardware.Light = 1;
        Pass(60);
        Assert.True(light.IsNight);

        hardware.Light = 6;
        Pass(10);
        Assert.False(light.IsNight);

        // Ya es de día hasta la noche siguiente, aunque se baje la persiana. Y sin luz, a mediodía se acaba.
        hardware.Light = 1;
        Pass(600);
        Assert.False(light.IsNight);
        Pass(16 * 3600);
        Assert.True(light.IsNight);
        Pass(8 * 3600);
        Assert.True(light.IsNight);
        Pass(5 * 3600);
        Assert.False(light.IsNight);

        void Pass(int seconds)
        {
            for (var second = 0; second < seconds; second++)
            {
                time.Now += TimeSpan.FromSeconds(1);
                light.Tick();
            }
        }
    }

    /// <summary>La noche es de tal hora a tal hora, haya la luz que haya.</summary>
    [Fact]
    public void Night_goes_by_the_hours_chosen()
    {
        var time = ManualTime.At(2027, 1, 2, 21, 0);
        var hardware = new Clock { Light = 1 };
        var preferences = new Preferences(time, new MemorySettings());
        preferences.Change(settings => settings with { NightFrom = new(0, 30), NightUntil = new(6, 0) });
        var light = new ScreenLight(time, hardware, preferences);
        Assert.False(IsNightAt(23, 59));
        Assert.True(IsNightAt(0, 30));
        hardware.Light = 26;
        Assert.True(IsNightAt(5, 59));
        Assert.Equal(0.15, light.Brightness);
        Assert.False(IsNightAt(6, 0));

        // La misma hora en los dos sitios es no tener noche.
        preferences.Change(settings => settings with { NightUntil = settings.NightFrom });
        Assert.False(IsNightAt(0, 30));

        bool IsNightAt(int hour, int minute)
        {
            do
            {
                time.Now += TimeSpan.FromMinutes(1);
            }
            while (time.GetLocalNow() is var now && (now.Hour, now.Minute) != (hour, minute));
            light.Tick();
            return light.IsNight;
        }
    }

    private sealed class Clock : IClockHardware
    {
        public event EventHandler? SensorsChanged
        {
            add { }
            remove { }
        }

        public event EventHandler<HardwareButton>? ButtonPressed
        {
            add { }
            remove { }
        }

        public double? Light { get; set; }

        public bool IsTimeSynced => true;

        public void SetBrightness(double level)
        {
        }

        public void StartAlarm(AlarmTone tone, double volume)
        {
        }

        public void StopAlarm()
        {
        }
    }

    private void For(int seconds, double light)
    {
        for (var second = 0; second < seconds; second++)
        {
            _room.Update(light, _now);
            _now += TimeSpan.FromSeconds(1);
        }
    }
}
