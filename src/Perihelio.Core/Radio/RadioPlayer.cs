using System.Diagnostics;
using System.Runtime.InteropServices;
using Perihelio.Core.Audio;

namespace Perihelio.Core.Radio;

public enum RadioState
{
    Stopped,
    Connecting,
    Playing,
    Failed,
}

public interface IRadio
{
    event EventHandler? Changed;

    Station? Station { get; }

    RadioState State { get; }

    /// <summary>Por qué no suena, cuando <see cref="State"/> es <see cref="RadioState.Failed"/>.</summary>
    string Problem { get; }

    double Volume { get; set; }

    void Play(Station station);

    void Stop();
}

/// <summary>Convierte una emisión en muestras para <see cref="ISpeaker"/>.</summary>
public interface IStreamDecoder
{
    /// <summary>Al cerrarlo desde otro hilo, una lectura a medias termina.</summary>
    /// <exception cref="SoundException">No se puede descodificar en este aparato.</exception>
    Stream Open(Uri stream);
}

/// <summary>
/// Pone una emisora y la vuelve a conectar si se corta. Lee en un hilo aparte; los cambios se avisan a
/// través de <paramref name="post"/>, que los lleva al hilo de la pantalla.
/// </summary>
public sealed class RadioPlayer(
    IStreamDecoder decoder, ISpeaker speaker, Action<Action> post, TimeSpan? retryDelay = null) : IRadio, IDisposable
{
    public const int Attempts = 5;

    /// <summary>Lo que se espera al altavoz cuando lo tiene otro: al cambiar de emisora, la de antes tarda un momento en soltarlo.</summary>
    private static readonly TimeSpan SpeakerLimit = TimeSpan.FromSeconds(3);

    private readonly TimeSpan _retryDelay = retryDelay ?? TimeSpan.FromSeconds(2);
    private CancellationTokenSource? _stop;
    private double _volume = 0.4;

    public event EventHandler? Changed;

    public Station? Station { get; private set; }

    public RadioState State { get; private set; }

    public string Problem { get; private set; } = "";

    public double Volume
    {
        get => Volatile.Read(ref _volume);
        set => Volatile.Write(ref _volume, value);
    }

    public void Play(Station station)
    {
        _stop?.Cancel();
        var stop = _stop = new CancellationTokenSource();
        Station = station;
        Set(RadioState.Connecting);
        new Thread(() => Run(station, stop.Token)) { IsBackground = true, Name = "Radio" }.Start();
    }

    public void Stop()
    {
        _stop?.Cancel();
        _stop = null;
        if (State != RadioState.Stopped)
        {
            Set(RadioState.Stopped);
        }
    }

    public void Dispose() => Stop();

    private void Run(Station station, CancellationToken stop)
    {
        for (var failures = 0; failures < Attempts;)
        {
            try
            {
                // Si llegó a sonar era un corte, no una emisora caída: se empieza a contar de nuevo.
                failures = Listen(station, stop) ? 1 : failures + 1;
            }
            catch (SoundException error)
            {
                Report(stop, RadioState.Failed, error.Message);
                return;
            }

            if (stop.IsCancellationRequested)
            {
                return;
            }

            Report(stop, RadioState.Connecting);
            if (stop.WaitHandle.WaitOne(_retryDelay))
            {
                return;
            }
        }

        Report(stop, RadioState.Failed, "No se puede conectar");
    }

    /// <returns>Si ha llegado a sonar.</returns>
    private bool Listen(Station station, CancellationToken stop)
    {
        using var sound = decoder.Open(station.Stream);
        using var closing = stop.Register(sound.Dispose);
        using var output = OpenSpeaker(stop);
        var block = new short[2048];
        var played = false;

        while (!stop.IsCancellationRequested)
        {
            var read = 0;
            try
            {
                read = sound.ReadAtLeast(MemoryMarshal.AsBytes(block.AsSpan()), block.Length * 2, throwOnEndOfStream: false);
            }
            catch (Exception error) when (error is IOException or ObjectDisposedException)
            {
                // Se ha cortado, o la hemos parado nosotros. Lo decide quien llama.
            }

            if (read < block.Length * 2)
            {
                break;
            }

            if (!played)
            {
                played = true;
                Report(stop, RadioState.Playing);
            }

            Audio.Volume.Apply(block, Volume);
            output.Write(block);
        }

        return played;
    }

    private ISpeakerStream OpenSpeaker(CancellationToken stop)
    {
        for (var since = Stopwatch.GetTimestamp(); ;)
        {
            try
            {
                return speaker.Open();
            }
            catch (SoundException) when (!stop.IsCancellationRequested && Stopwatch.GetElapsedTime(since) < SpeakerLimit)
            {
                stop.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(50));
            }
        }
    }

    private void Report(CancellationToken stop, RadioState state, string problem = "") => post(() =>
    {
        // Puede llegar tarde, cuando ya se ha puesto otra emisora.
        if (!stop.IsCancellationRequested)
        {
            Set(state, problem);
        }
    });

    private void Set(RadioState state, string problem = "")
    {
        State = state;
        Problem = problem;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
