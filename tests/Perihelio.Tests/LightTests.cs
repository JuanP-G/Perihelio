using Perihelio.Core.Audio;
using Perihelio.Core.Hardware;
using Perihelio.Core.Settings;

namespace Perihelio.Tests;

public sealed class LightTests
{
    private readonly RoomLight _room = new();
    private TimeSpan _now;

    /// <summary>Lo que pasó en el reloj de verdad: se tapó un momento y la habitación, que daba 6, ya no lo sacó del rojo.</summary>
    [Fact]
    public void A_dim_room_is_not_night()
    {
        For(1, 6);
        Assert.False(_room.IsDark);
        For(20, 1);
        Assert.True(_room.IsDark);
        For(1, 5);
        Assert.False(_room.IsDark);
    }

    [Fact]
    public void A_hand_over_the_sensor_is_not_night()
    {
        For(5, 12);
        For(4, 1);
        Assert.False(_room.IsDark);
        For(1, 12);
        For(4, 1);
        Assert.False(_room.IsDark);
        For(2, 1);
        Assert.True(_room.IsDark);
    }

    [Fact]
    public void The_same_light_does_not_flicker()
    {
        For(5, 6);
        var still = _room.Brightness;
        foreach (var light in new[] { 5, 6, 7, 6, 5, 7, 6, 6 })
        {
            For(1, light);
            Assert.InRange(_room.Brightness, still - 0.05, still + 0.05);
        }
    }

    [Fact]
    public void A_lamp_is_followed_little_by_little_until_the_end()
    {
        For(1, 6);
        var dim = _room.Brightness;
        Assert.InRange(dim, 0.4, 0.55);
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
