using Perihelio.Core.Alarms;

namespace Perihelio.Tests;

public sealed class AlarmScheduleTests
{
    // El 31 de diciembre de 2026 es jueves.
    private static readonly DateTimeOffset Thursday = ManualTime.Local(2026, 12, 31, 22, 0);

    [Fact]
    public void One_shot_alarm_rings_tomorrow_when_todays_time_has_passed() =>
        AssertNext(ManualTime.Local(2027, 1, 1, 7, 30), Make.Alarm(7, 30), Thursday);

    [Fact]
    public void One_shot_alarm_rings_today_when_the_time_is_still_ahead() =>
        AssertNext(ManualTime.Local(2026, 12, 31, 23, 15), Make.Alarm(23, 15), Thursday);

    [Fact]
    public void Repeating_alarm_skips_days_that_are_off() =>
        AssertNext(ManualTime.Local(2027, 1, 4, 7, 0), Make.Alarm(7, 0, WeekDays.Monday), Thursday);

    [Fact]
    public void Alarm_of_the_same_weekday_waits_a_whole_week() =>
        AssertNext(ManualTime.Local(2027, 1, 7, 7, 0), Make.Alarm(7, 0, WeekDays.Thursday), Thursday);

    [Fact]
    public void Alarm_at_midnight_belongs_to_the_day_that_starts() =>
        AssertNext(ManualTime.Local(2027, 1, 1, 0, 0), Make.Alarm(0, 0, WeekDays.Friday), Thursday);

    [Fact]
    public void Disabled_alarm_never_rings() =>
        Assert.Null(AlarmSchedule.Next(Make.Alarm(7, 0, enabled: false), Thursday, ManualTime.Madrid));

    [Fact]
    public void Alarm_in_the_hour_that_spring_skips_still_rings()
    {
        // El 28 de marzo de 2027 se pasa de las 2:00 a las 3:00.
        var next = AlarmSchedule.Next(Make.Alarm(2, 30), ManualTime.Local(2027, 3, 28, 0, 0), ManualTime.Madrid);
        Assert.Equal(new DateTimeOffset(2027, 3, 28, 1, 30, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Alarm_in_the_hour_that_autumn_repeats_rings_once()
    {
        // El 31 de octubre de 2027 las 2:30 pasan dos veces: a las 0:30 y a la 1:30 UTC.
        var alarm = Make.Alarm(2, 30, WeekDays.All);
        var first = AlarmSchedule.Next(alarm, ManualTime.Local(2027, 10, 31, 0, 0), ManualTime.Madrid);
        Assert.Equal(new DateTimeOffset(2027, 10, 31, 0, 30, 0, TimeSpan.Zero), first);
        Assert.Equal(ManualTime.Local(2027, 11, 1, 2, 30), AlarmSchedule.Next(alarm, first!.Value, ManualTime.Madrid));
    }

    private static void AssertNext(DateTimeOffset expected, Alarm alarm, DateTimeOffset after) =>
        Assert.Equal(expected, AlarmSchedule.Next(alarm, after, ManualTime.Madrid));
}

public sealed class AlarmEngineTests
{
    private readonly ManualTime _time = ManualTime.At(2026, 12, 31, 7, 29);

    [Fact]
    public void Rings_when_its_time_comes_and_not_before()
    {
        var engine = Create(Make.Alarm(7, 30, WeekDays.All));
        Advance(engine, TimeSpan.FromSeconds(59));
        Assert.False(engine.IsRinging);
        Advance(engine, TimeSpan.FromSeconds(1));
        Assert.True(engine.IsRinging);
    }

    [Fact]
    public void Does_not_ring_again_in_the_same_minute_after_being_stopped()
    {
        var engine = Create(Make.Alarm(7, 30, WeekDays.All));
        Advance(engine, TimeSpan.FromMinutes(1));
        engine.Stop();
        Advance(engine, TimeSpan.FromSeconds(1));
        Assert.False(engine.IsRinging);
    }

    [Fact]
    public void One_shot_alarm_turns_itself_off_and_that_is_saved()
    {
        var store = new MemoryStore(Make.Alarm(7, 30));
        var engine = new AlarmEngine(_time, store);
        Advance(engine, TimeSpan.FromMinutes(1));
        Assert.True(engine.IsRinging);
        Assert.False(Assert.Single(store.Saved).Enabled);
    }

    [Fact]
    public void Snoozed_alarm_rings_again()
    {
        var engine = Create(Make.Alarm(7, 30));
        Advance(engine, TimeSpan.FromMinutes(1));
        engine.Snooze();
        Assert.False(engine.IsRinging);
        Assert.Equal(_time.Now + AlarmEngine.SnoozeLength, engine.NextRing);
        Advance(engine, AlarmEngine.SnoozeLength);
        Assert.True(engine.IsRinging);
    }

    [Fact]
    public void Clock_corrected_by_hours_does_not_ring_for_the_past()
    {
        var engine = Create(Make.Alarm(7, 30, WeekDays.All));
        Advance(engine, TimeSpan.FromHours(5));
        Assert.False(engine.IsRinging);
    }

    [Fact]
    public void Clock_corrected_backwards_keeps_the_alarm()
    {
        var engine = Create(Make.Alarm(7, 30, WeekDays.All));
        Advance(engine, TimeSpan.FromHours(-2));
        Assert.False(engine.IsRinging);
        Advance(engine, TimeSpan.FromMinutes(118));
        Advance(engine, TimeSpan.FromMinutes(3));
        Assert.True(engine.IsRinging);
    }

    /// <summary>Se va la luz un rato: al volver, el reloj sigue en la última hora guardada hasta que la pregunta por internet.</summary>
    [Theory]
    [InlineData(39, true)]
    [InlineData(41, false)]
    public void Alarm_missed_in_a_power_cut_rings_only_if_it_was_just_now(int backAt, bool rings)
    {
        var engine = Create(Make.Alarm(7, 30, WeekDays.All));
        Advance(engine, TimeSpan.FromSeconds(20));
        Advance(engine, TimeSpan.FromMinutes(backAt - 29));
        Assert.Equal(rings, engine.IsRinging);
    }

    [Fact]
    public void Alarm_already_stopped_does_not_come_back_after_a_power_cut()
    {
        var store = new MemoryStore(Make.Alarm(7, 30, WeekDays.All));
        var engine = new AlarmEngine(_time, store);
        Advance(engine, TimeSpan.FromMinutes(1));
        Assert.True(engine.IsRinging);

        // Cortada mientras sonaba, vuelve a sonar.
        _time.Now -= TimeSpan.FromMinutes(1);
        engine = new AlarmEngine(_time, new MemoryStore([.. engine.Alarms]));
        Advance(engine, TimeSpan.FromMinutes(5));
        Assert.True(engine.IsRinging);

        // Apagada a mano, no; pero la de mañana sí.
        engine.Stop();
        _time.Now -= TimeSpan.FromMinutes(5);
        engine = new AlarmEngine(_time, new MemoryStore([.. engine.Alarms]));
        Advance(engine, TimeSpan.FromMinutes(5));
        Assert.False(engine.IsRinging);
        Advance(engine, TimeSpan.FromHours(23));
        Advance(engine, TimeSpan.FromMinutes(56));
        Assert.True(engine.IsRinging);
    }

    private AlarmEngine Create(params Alarm[] alarms) => new(_time, new MemoryStore(alarms));

    private void Advance(AlarmEngine engine, TimeSpan by)
    {
        _time.Now += by;
        engine.Tick();
    }
}

public sealed class JsonAlarmStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("perihelio-").FullName;

    private string File => Path.Combine(_folder, "datos", "alarmas.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Alarms_survive_a_restart()
    {
        Alarm[] alarms = [Make.Alarm(7, 30, WeekDays.Weekdays), Make.Alarm(10, 5, enabled: false)];
        alarms[1] = alarms[1] with { Tone = "Arpa", Station = "LOS40" };
        new JsonAlarmStore(File).Save(alarms);
        Assert.Equal(alarms, new JsonAlarmStore(File).Load());
    }

    [Fact]
    public void Alarms_from_before_there_were_tones_still_load()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(
            File, """[{"Id":"735941e2-2c6c-44b5-bbe9-5d05bbec69ff","Time":"15:49:00","Days":6,"Enabled":true}]""");
        var alarm = Assert.Single(new JsonAlarmStore(File).Load());
        Assert.Equal((new TimeOnly(15, 49), true, null, null), (alarm.Time, alarm.Enabled, alarm.Tone, alarm.Station));
    }

    [Fact]
    public void Damaged_file_is_set_aside_instead_of_stopping_the_clock()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, "[{\"Id\":");
        Assert.Empty(new JsonAlarmStore(File).Load());
        Assert.True(System.IO.File.Exists(File + ".roto"));
    }
}
