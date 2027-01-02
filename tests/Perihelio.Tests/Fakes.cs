using Perihelio.Core.Alarms;
using Perihelio.Core.Audio;
using Perihelio.Core.Network;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;
using Perihelio.Core.Weather;

namespace Perihelio.Tests;

/// <summary>Una hora que solo avanza cuando la prueba lo dice, siempre en Madrid.</summary>
internal sealed class ManualTime(DateTimeOffset start) : TimeProvider
{
    /// <summary>Windows la llama de otra manera.</summary>
    public static readonly TimeZoneInfo Madrid =
        TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "Romance Standard Time" : "Europe/Madrid");

    private readonly DateTimeOffset _start = start;

    public DateTimeOffset Now { get; set; } = start;

    public override TimeZoneInfo LocalTimeZone => Madrid;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public static ManualTime At(int year, int month, int day, int hour, int minute) => new(Local(year, month, day, hour, minute));

    public static DateTimeOffset Local(int year, int month, int day, int hour, int minute)
    {
        var local = new DateTime(year, month, day, hour, minute, 0);
        return new DateTimeOffset(local, Madrid.GetUtcOffset(local));
    }

    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();

    public override long GetTimestamp() => (Now - _start).Ticks;
}

internal sealed class MemoryStore(params Alarm[] alarms) : IAlarmStore
{
    public IReadOnlyList<Alarm> Saved { get; private set; } = alarms;

    public IReadOnlyList<Alarm> Load() => Saved;

    public void Save(IReadOnlyList<Alarm> alarms) => Saved = [.. alarms];
}

internal static class Make
{
    public static Alarm Alarm(int hour, int minute, WeekDays days = WeekDays.None, bool enabled = true) =>
        new(Guid.NewGuid(), new TimeOnly(hour, minute), days, enabled);
}

internal sealed class FakeWeather : IWeather
{
    public event EventHandler? Changed;

    public City? City { get; private set; }

    public WeatherReport? Report { get; private set; }

    public void Set(WeatherReport? report)
    {
        Report = report;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Tick()
    {
    }

    public void Choose(City city) => City = city;
}

internal sealed class NoCity : ICityStore
{
    public City? Load() => null;

    public void Save(City city)
    {
    }
}

internal sealed class NoWeather : IWeatherSource
{
    public Task<WeatherReport> GetAsync(City city, CancellationToken cancel) =>
        throw new InvalidOperationException("Las pruebas no salen a internet.");
}

internal sealed class MemorySettings : ISettingsStore
{
    public ClockSettings Saved { get; private set; } = new();

    public int Saves { get; private set; }

    public ClockSettings Load() => Saved;

    public void Save(ClockSettings settings) => (Saved, Saves) = (settings, Saves + 1);
}

/// <summary>Un wifi que cambia de estado cuando la prueba lo dice.</summary>
internal sealed class FakeWifi : IWifi
{
    public event EventHandler? Changed;

    public WifiState State { get; private set; }

    public string? Name { get; private set; }

    public IReadOnlyList<WifiNetwork> Networks { get; private set; } = [];

    public bool IsSearching { get; private set; }

    public (string Name, string Password)? Asked { get; private set; }

    public void Search()
    {
        IsSearching = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Find(params WifiNetwork[] networks)
    {
        (Networks, IsSearching) = (networks, false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Connect(WifiNetwork network, string password)
    {
        Asked = (network.Name, password);
        Become(WifiState.Connecting, network.Name);
    }

    public void Forget() => Become(WifiState.Disconnected, null);

    public void Become(WifiState state, string? name)
    {
        (State, Name) = (state, name);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Una radio que no se conecta a nada: cambia de estado cuando la prueba lo dice.</summary>
internal sealed class FakeRadio : IRadio
{
    public event EventHandler? Changed;

    public Station? Station { get; private set; }

    public RadioState State { get; private set; }

    public string Problem { get; private set; } = "";

    public double Volume { get; set; }

    public void Play(Station station)
    {
        Station = station;
        Become(RadioState.Connecting);
    }

    public void Stop() => Become(RadioState.Stopped);

    /// <summary>Como recién encendido: sin ninguna emisora elegida.</summary>
    public void Forget()
    {
        Station = null;
        Stop();
    }

    public void Become(RadioState state, string problem = "")
    {
        (State, Problem) = (state, problem);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Un altavoz mudo que apunta lo que le llega.</summary>
internal sealed class SilentSpeaker : ISpeaker
{
    private int _loudest;
    private int _open;

    public int Loudest => Volatile.Read(ref _loudest);

    public int Open => Volatile.Read(ref _open);

    /// <summary>Cuántas veces falla al abrirse antes de ir bien.</summary>
    public int Failures { get; set; }

    /// <summary>Como el del reloj: mientras lo tiene uno, los demás no pueden abrirlo.</summary>
    public bool IsExclusive { get; set; }

    ISpeakerStream ISpeaker.Open()
    {
        if (Failures-- > 0 || (IsExclusive && Open > 0))
        {
            throw new SoundException("No hay altavoz");
        }

        Interlocked.Increment(ref _open);
        return new Output(this);
    }

    private sealed class Output(SilentSpeaker speaker) : ISpeakerStream
    {
        public void Write(ReadOnlySpan<short> samples)
        {
            foreach (var sample in samples)
            {
                speaker._loudest = Math.Max(speaker._loudest, Math.Abs((int)sample));
            }

            Thread.Sleep(1);
        }

        public void Dispose() => Interlocked.Decrement(ref speaker._open);
    }
}

internal sealed class NoStream : IStreamDecoder
{
    public Stream Open(Uri stream) => throw new InvalidOperationException("Las pruebas no salen a internet.");
}
