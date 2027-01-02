using Perihelio.Core.Alarms;
using Perihelio.Core.Audio;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;

namespace Perihelio.Tests;

public sealed class SoundTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);

    private readonly SilentSpeaker _speaker = new();
    private readonly Lock _lock = new();

    [Fact]
    public void Radio_connects_plays_and_lets_go_of_everything()
    {
        var decoder = new Decoder(() => new Tone(endless: true));
        using var radio = Radio(decoder);
        radio.Volume = 1;
        radio.Play(Station.All[0]);
        Until(() => radio.State == RadioState.Playing && _speaker.Loudest > 9000);

        radio.Stop();
        Assert.Equal(RadioState.Stopped, radio.State);
        Until(() => decoder.Opened == 1 && decoder.StillOpen == 0 && _speaker.Open == 0);
    }

    [Fact]
    public void Changing_station_closes_the_previous_one()
    {
        var decoder = new Decoder(() => new Tone(endless: true));
        using var radio = Radio(decoder);
        radio.Play(Station.All[0]);
        Until(() => radio.State == RadioState.Playing);
        radio.Play(Station.All[1]);
        Until(() => radio.State == RadioState.Playing && decoder.Opened == 2 && decoder.StillOpen == 1);
        Assert.Equal(Station.All[1], radio.Station);
    }

    [Fact]
    public void Dead_station_gives_up_and_says_so()
    {
        var decoder = new Decoder(() => new MemoryStream());
        using var radio = Radio(decoder);
        radio.Play(Station.All[0]);
        Until(() => radio.State == RadioState.Failed);
        Assert.Equal("No se puede conectar", radio.Problem);
        Assert.Equal(RadioPlayer.Attempts, decoder.Opened);
    }

    [Fact]
    public void Cut_station_connects_again()
    {
        var decoder = new Decoder(() => new Tone(endless: false));
        using var radio = Radio(decoder);
        radio.Play(Station.All[0]);

        // Muchos más cortes que intentos: como cada vez llega a sonar, no se rinde.
        Until(() => decoder.Opened > RadioPlayer.Attempts * 2);
        Assert.NotEqual(RadioState.Failed, radio.State);
    }

    /// <summary>Lo que pasó en el reloj de verdad: con el wifi flojo, la radio se callaba cada 10 segundos.</summary>
    [Fact]
    public async Task Sound_is_kept_ahead_for_when_the_next_piece_is_late()
    {
        var ahead = (int)(SoundAhead.Length.TotalSeconds * ISpeaker.SampleRate / SoundAhead.BlockLength);

        // Aunque nadie escuche, lee hasta llenar la reserva y ahí se para: un bloque más, que espera sitio.
        using var endless = new Pieces();
        using var full = new SoundAhead(endless);
        endless.Give(ahead + 50);
        Until(() => endless.Taken == ahead + 1);
        await Task.Delay(100);
        Assert.Equal(ahead + 1, endless.Taken);

        // No llega nada más, y aun así hay sonido de sobra.
        using var source = new Pieces();
        using var sound = new SoundAhead(source);
        source.Give(ahead);
        Until(() => source.Taken == ahead);
        await Task.Delay(100);
        for (var i = 0; i < ahead; i++)
        {
            Assert.NotNull(sound.Next());
        }

        // Al vaciarse no suena a trompicones: espera a juntar unos segundos.
        var next = Task.Run(sound.Next);
        source.Give(5);
        await Task.Delay(100);
        Assert.False(next.IsCompleted);
        source.Give((int)(SoundAhead.Refill.TotalSeconds * ISpeaker.SampleRate / SoundAhead.BlockLength));
        Assert.NotNull(await next.WaitAsync(Soon));
    }

    /// <summary>La SER manda 30 segundos de golpe al conectar: oírlos era ir 30 segundos por detrás del partido.</summary>
    [Fact]
    public async Task Old_sound_is_skipped_to_be_near_the_live()
    {
        var second = ISpeaker.SampleRate / SoundAhead.BlockLength;
        using var source = new Pieces();
        using var sound = new SoundAhead(source, skipsOld: true);
        source.Give(30 * second);
        Until(() => source.Taken == 30 * second);

        // Después sigue a su ritmo, y con eso se sabe que lo de golpe ya ha pasado.
        var played = 0;
        var playing = Task.Run(() =>
        {
            while (sound.Next() is not null)
            {
                Interlocked.Increment(ref played);
            }
        });
        for (var i = 0; i < 10; i++)
        {
            await Task.Delay(100);
            source.Give(2);
        }

        // Cinco segundos, más lo que ha llegado mientras.
        Until(() => Volatile.Read(ref played) >= 5 * second);
        await Task.Delay(100);
        Assert.InRange(Volatile.Read(ref played), 5 * second, (5 * second) + 25);
        sound.Dispose();
        await playing.WaitAsync(Soon);
    }

    [Theory]
    [InlineData("https://ejemplo.es/vivo/lista.m3u8?a=b", true)]
    [InlineData("https://ejemplo.es/vivo.mp3", false)]
    public void Stations_in_pieces_are_known(string address, bool isInPieces) =>
        Assert.Equal(isInPieces, new Uri(address).IsInPieces());

    [Fact]
    public void Missing_program_is_told_and_not_retried()
    {
        var decoder = new Decoder(() => throw new SoundException("Falta el programa ffmpeg"));
        using var radio = Radio(decoder);
        radio.Play(Station.All[0]);
        Until(() => radio.State == RadioState.Failed);
        Assert.Equal("Falta el programa ffmpeg", radio.Problem);
        Assert.Equal(1, decoder.Opened);
    }

    [Fact]
    public void Alarm_sounds_softly_first_and_insists_if_the_speaker_fails()
    {
        _speaker.Failures = 1;
        using var alarm = new AlarmSound(_speaker);
        alarm.Start(AlarmTone.Default, 1);
        Until(() => _speaker.Loudest > 1000);
        Assert.True(_speaker.Loudest < short.MaxValue / 2);
        alarm.Stop();
        Until(() => _speaker.Open == 0);
    }

    [Fact]
    public void Every_tone_is_loud_and_repeats_without_a_click() => Assert.All(AlarmTone.All, tone =>
    {
        Assert.InRange(Math.Abs((int)tone.Samples[^1]), 0, 50);
        Assert.InRange(Math.Abs((int)tone.Samples[0]), 0, 50);
        Assert.InRange(tone.Samples.Max(sample => Math.Abs((int)sample)), 25000, short.MaxValue);

        // En ningún momento se queda callado más de un segundo y medio.
        var silence = 0;
        foreach (var sample in tone.Samples)
        {
            silence = Math.Abs((int)sample) > 300 ? 0 : silence + 1;
            Assert.True(silence < ISpeaker.SampleRate * 1.5);
        }
    });

    [Fact]
    public void Changing_the_tone_does_not_leave_two_sounding()
    {
        using var alarm = new AlarmSound(_speaker);
        foreach (var tone in AlarmTone.All)
        {
            alarm.Start(tone, 1);
        }

        Until(() => _speaker.Loudest > 0 && _speaker.Open == 1);
        alarm.Stop();
        Until(() => _speaker.Open == 0);
    }

    /// <summary>Lo que pasó en el reloj de verdad: al cambiar deprisa de emisora decía que no había altavoz.</summary>
    [Fact]
    public void Changing_station_waits_for_the_speaker()
    {
        _speaker.IsExclusive = true;
        var states = new List<RadioState>();
        using var radio = Radio(new Decoder(() => new Tone(endless: true)));
        radio.Changed += (_, _) => states.Add(radio.State);
        foreach (var station in Station.All.Take(8))
        {
            radio.Play(station);
            Thread.Sleep(15);
        }

        Until(() => radio.State == RadioState.Playing && _speaker.Open == 1);
        Post(() => Assert.DoesNotContain(RadioState.Failed, states));
        radio.Stop();
        Until(() => _speaker.Open == 0);
    }

    [Fact]
    public void Unknown_tone_is_the_usual_one()
    {
        Assert.Same(AlarmTone.Default, AlarmTone.Find("Uno que ya no existe"));
        Assert.Equal(AlarmTone.All.Count, AlarmTone.All.Select(tone => tone.Name).Distinct().Count());
    }

    [Fact]
    public void Every_station_is_secure_and_only_once()
    {
        Assert.All(Station.All, station => Assert.Equal("https", station.Stream.Scheme));
        Assert.Equal(Station.All.Count, Station.All.Select(station => station.Name).Distinct().Count());
        Assert.Equal(Station.All.Count, Station.All.Select(station => station.Stream).Distinct().Count());
    }

    [Fact]
    public void Search_ignores_accents_spaces_and_case()
    {
        var plain = "áàéèíïóòúüñç".Zip("aaeeiioouunc").ToDictionary(pair => pair.First, pair => pair.Second);
        Assert.Equal("COPE Córdoba", Station.Search("cope cor").First().Name);
        Assert.Equal("Cadena SER", Station.Search("CADENASER").First().Name);
        Assert.Equal("Radio 3", Station.Search("radio 3").First().Name);
        Assert.Empty(Station.Search("  "));

        // Si una emisora nueva trae otra letra rara, no se podría encontrar escribiendo sin ella.
        Assert.All(Station.All, station => Assert.Contains(
            station, Station.Search(string.Concat(station.Name.Select(letter => char.IsAscii(letter) ? letter : plain[char.ToLowerInvariant(letter)])))));
        Assert.Empty(Station.Search("zzz"));
    }

    [Fact]
    public void Settings_are_saved_once_when_the_bar_stops()
    {
        var time = ManualTime.At(2026, 12, 31, 12, 0);
        var store = new MemorySettings();
        var preferences = new Preferences(time, store);
        for (var i = 1; i <= 50; i++)
        {
            var level = i / 100.0;
            preferences.Change(settings => settings with { Brightness = level });
            preferences.Tick();
        }

        Assert.Equal(0, store.Saves);
        time.Now += TimeSpan.FromSeconds(3);
        preferences.Tick();
        preferences.Tick();
        Assert.Equal(1, store.Saves);
        Assert.Equal(0.5, store.Saved.Brightness);
    }

    [Fact]
    public void Settings_file_survives_a_restart_and_a_bad_edit()
    {
        var folder = Directory.CreateTempSubdirectory("perihelio-").FullName;
        try
        {
            var file = Path.Combine(folder, "ajustes.json");
            var store = new JsonSettingsStore(file);
            Assert.Equal(0.7, store.Load().AlarmVolume);
            store.Save(new ClockSettings { Favorites = ["Rock FM"], LastStation = "Radio 3", AlarmVolume = 0.5 });
            var loaded = store.Load();
            Assert.Equal(["Rock FM"], loaded.Favorites);
            Assert.Equal((0.5, "Radio 3"), (loaded.AlarmVolume, loaded.LastStation));

            File.WriteAllText(file, """{"AlarmVolume":0,"Brightness":7,"BrightnessShift":0.43,"Favorites":null}""");
            loaded = store.Load();
            Assert.Equal((ClockSettings.MinimumAlarmVolume, 1), (loaded.AlarmVolume, loaded.Brightness));
            Assert.Equal(ClockSettings.LargestShift, loaded.BrightnessShift);
            Assert.Empty(loaded.Favorites);

            File.WriteAllText(file, "{mal");
            Assert.Equal(0.7, store.Load().AlarmVolume);
            Assert.True(File.Exists(file + ".roto"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static void Until(Func<bool> condition) =>
        Assert.True(SpinWait.SpinUntil(condition, Soon), "No ha pasado a tiempo.");

    private RadioPlayer Radio(IStreamDecoder decoder) => new(decoder, _speaker, Post, TimeSpan.FromMilliseconds(5));

    private void Post(Action action)
    {
        lock (_lock)
        {
            action();
        }
    }

    private sealed class Decoder(Func<Stream> open) : IStreamDecoder
    {
        private readonly List<Stream> _streams = [];
        private int _opened;

        public int Opened => Volatile.Read(ref _opened);

        public int StillOpen
        {
            get
            {
                lock (_streams)
                {
                    return _streams.Count(stream => stream.CanRead);
                }
            }
        }

        public Stream Open(Uri stream)
        {
            Interlocked.Increment(ref _opened);
            var opened = open();
            lock (_streams)
            {
                _streams.Add(opened);
            }

            return opened;
        }
    }

    /// <summary>Una emisión que solo tiene los bloques que se le dan.</summary>
    private sealed class Pieces : MemoryStream
    {
        private readonly SemaphoreSlim _given = new(0);
        private int _read;

        public int Taken => Volatile.Read(ref _read);

        public void Give(int blocks) => _given.Release(blocks);

        public override int Read(Span<byte> buffer)
        {
            _given.Wait();
            Interlocked.Increment(ref _read);
            return buffer.Length;
        }

        protected override void Dispose(bool disposing) => _given.Release();
    }

    /// <summary>Un tono cuadrado, sin fin o de un segundo escaso.</summary>
    private sealed class Tone(bool endless) : MemoryStream(Samples(), writable: false)
    {
        public override int Read(Span<byte> buffer)
        {
            var read = base.Read(buffer);
            if (read == 0 && endless)
            {
                Position = 0;
                read = base.Read(buffer);
            }

            return read;
        }

        private static byte[] Samples()
        {
            var bytes = new byte[40960];
            for (var i = 0; i < bytes.Length; i += 2)
            {
                BitConverter.TryWriteBytes(bytes.AsSpan(i), (short)(i / 200 % 2 == 0 ? 10000 : -10000));
            }

            return bytes;
        }
    }
}
