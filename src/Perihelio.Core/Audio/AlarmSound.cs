namespace Perihelio.Core.Audio;

/// <summary>
/// El sonido de la alarma. Se genera aquí, sin archivos ni internet, para que suene siempre. Empieza suave
/// y sube en veinte segundos.
/// </summary>
public sealed class AlarmSound(ISpeaker speaker) : IDisposable
{
    private const double RiseSeconds = 20;
    private const double StartsAt = 0.35;

    private static readonly Lazy<short[]> Melody = new(CreateMelody);

    private CancellationTokenSource? _stop;

    public void Start(double volume)
    {
        if (_stop is null)
        {
            _stop = new CancellationTokenSource();
            var stop = _stop.Token;
            new Thread(() => Loop(volume, stop)) { IsBackground = true, Name = "Alarma" }.Start();
        }
    }

    public void Stop()
    {
        _stop?.Cancel();
        _stop = null;
    }

    public void Dispose() => Stop();

    /// <summary>Cuatro notas de un acorde de mi mayor, como una marimba, y un silencio.</summary>
    public static short[] CreateMelody()
    {
        double[] notes = [659.26, 830.61, 987.77, 1318.51];
        const double between = 0.22;
        const double length = 2.6;
        var samples = new double[(int)(ISpeaker.SampleRate * length)];

        for (var n = 0; n < notes.Length; n++)
        {
            var start = (int)(n * between * ISpeaker.SampleRate);
            for (var i = start; i < samples.Length; i++)
            {
                var t = (i - start) / (double)ISpeaker.SampleRate;
                var attack = Math.Min(1, t / 0.006);
                var body = Math.Sin(Math.Tau * notes[n] * t) * Math.Exp(-t * 4.5);
                var strike = Math.Sin(Math.Tau * notes[n] * 3.93 * t) * Math.Exp(-t * 16) * 0.25;
                samples[i] += attack * (body + strike);
            }
        }

        // Los últimos instantes bajan a cero para que la repetición no haga un chasquido.
        const int fade = 2000;
        for (var i = 0; i < fade; i++)
        {
            samples[^(i + 1)] *= i / (double)fade;
        }

        var peak = samples.Max(Math.Abs);
        return [.. samples.Select(sample => (short)(sample / peak * short.MaxValue * 0.9))];
    }

    private void Loop(double volume, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var output = speaker.Open();
                Play(output, volume, stop);
            }
            catch (SoundException)
            {
                // Es la alarma: se sigue intentando mientras esté sonando.
                stop.WaitHandle.WaitOne(TimeSpan.FromSeconds(1));
            }
        }
    }

    private static void Play(ISpeakerStream output, double volume, CancellationToken stop)
    {
        var melody = Melody.Value;
        var block = new short[1024];
        for (long position = 0; !stop.IsCancellationRequested; position += block.Length)
        {
            for (var i = 0; i < block.Length; i++)
            {
                block[i] = melody[(position + i) % melody.Length];
            }

            var rise = Math.Min(1, StartsAt + ((1 - StartsAt) * position / ISpeaker.SampleRate / RiseSeconds));
            Volume.Apply(block, volume * rise);
            output.Write(block);
        }
    }
}
