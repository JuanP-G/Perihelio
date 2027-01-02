namespace Perihelio.Core.Audio;

/// <summary>Repite un tono hasta que se pare. Empieza suave y sube en veinte segundos.</summary>
public sealed class AlarmSound(ISpeaker speaker) : IDisposable
{
    private const double RiseSeconds = 20;
    private const double StartsAt = 0.35;

    private CancellationTokenSource? _stop;
    private AlarmTone? _tone;

    /// <summary>La parte del volumen que toca cuando lleva ese tiempo sonando.</summary>
    public static double Rise(double seconds) => Math.Min(1, StartsAt + ((1 - StartsAt) * seconds / RiseSeconds));

    public void Start(AlarmTone tone, double volume)
    {
        if (tone != _tone)
        {
            Stop();
            _tone = tone;
            _stop = new CancellationTokenSource();
            var stop = _stop.Token;
            new Thread(() => Loop(tone, volume, stop)) { IsBackground = true, Name = "Alarma" }.Start();
        }
    }

    public void Stop()
    {
        _stop?.Cancel();
        (_stop, _tone) = (null, null);
    }

    public void Dispose() => Stop();

    private void Loop(AlarmTone tone, double volume, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var output = speaker.Open();
                Play(output, tone.Samples, volume, stop);
            }
            catch (SoundException)
            {
                // Es la alarma: se sigue intentando mientras esté sonando. La radio tarda un momento en soltar el altavoz.
                stop.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(200));
            }
        }
    }

    private static void Play(ISpeakerStream output, IReadOnlyList<short> samples, double volume, CancellationToken stop)
    {
        var block = new short[1024];
        for (long position = 0; !stop.IsCancellationRequested; position += block.Length)
        {
            for (var i = 0; i < block.Length; i++)
            {
                block[i] = samples[(int)((position + i) % samples.Count)];
            }

            Volume.Apply(block, volume * Rise(position / (double)ISpeaker.SampleRate));
            output.Write(block);
        }
    }
}
