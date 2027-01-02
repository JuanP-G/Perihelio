using System.Diagnostics;
using System.Runtime.InteropServices;
using Perihelio.Core.Audio;

namespace Perihelio.Core.Radio;

/// <summary>
/// Lee una emisión por adelantado en un hilo aparte. Muchas emisoras llegan en trozos de 10 segundos: sin esta reserva, con un
/// wifi flojo se callan cada 10 segundos, lo que tarde en bajar el siguiente.
/// </summary>
/// <remarks>
/// Guardar no retrasa: es sonido que ya ha llegado. Lo que retrasa es lo que mandan de golpe las emisoras al conectar, que ya es viejo:
/// la SER, 30 segundos. De las que llegan seguidas se tira lo que pasa de <see cref="Behind"/>; las que llegan en trozos lo necesitan.
/// </remarks>
public sealed class SoundAhead : IDisposable
{
    public const int BlockLength = 2048;

    /// <summary>Lo que se guarda como mucho. Son menos de 2 MB.</summary>
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(20);

    /// <summary>Lo que se junta antes de sonar, al empezar y cada vez que se vacía: mejor una pausa que muchas seguidas.</summary>
    public static readonly TimeSpan Refill = TimeSpan.FromSeconds(2);

    /// <summary>Lo que se queda por detrás del directo una emisora que llega seguida.</summary>
    public static readonly TimeSpan Behind = TimeSpan.FromSeconds(5);

    /// <summary>Cada cuánto se mira si sigue llegando de golpe, que es más de cuatro veces más deprisa de lo que suena.</summary>
    private static readonly TimeSpan Look = TimeSpan.FromMilliseconds(250);
    private const int Burst = 4;

    /// <summary>Hasta cuándo se busca el directo. Lo que aún llegue de golpe es un archivo, y se oye desde donde esté.</summary>
    private static readonly TimeSpan CatchUpLimit = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan MostSkipped = TimeSpan.FromMinutes(1);

    private readonly Stream _sound;
    private readonly Queue<short[]> _blocks = new();
    private bool _isEnded;
    private bool _isFilling = true;
    private bool _isCatchingUp;
    private long? _startedAt;
    private long _lookedAt;
    private int _sinceLook;
    private int _skipped;

    /// <param name="skipsOld">Si lo que llega de golpe al empezar se tira, para ir más cerca del directo.</param>
    public SoundAhead(Stream sound, bool skipsOld = false)
    {
        _sound = sound;
        _isCatchingUp = skipsOld;
        new Thread(Read) { IsBackground = true, Name = "Radio, lectura" }.Start();
    }

    private static int Blocks(TimeSpan length) => (int)(length.TotalSeconds * ISpeaker.SampleRate / BlockLength);

    /// <summary>Espera al siguiente bloque. Es null cuando la emisión se ha acabado y ya no queda nada guardado.</summary>
    public short[]? Next()
    {
        lock (_blocks)
        {
            while ((_isCatchingUp || (_isFilling && _blocks.Count < Blocks(Refill))) && !_isEnded)
            {
                Monitor.Wait(_blocks);
            }

            var block = _blocks.TryDequeue(out var next) ? next : null;
            _isFilling = _blocks.Count == 0;
            Monitor.PulseAll(_blocks);
            return block;
        }
    }

    /// <summary>Deja de leer y olvida lo guardado, también si alguien está esperando en <see cref="Next"/>.</summary>
    public void Dispose()
    {
        lock (_blocks)
        {
            _isEnded = true;
            _blocks.Clear();
            Monitor.PulseAll(_blocks);
        }

        _sound.Dispose();
    }

    private void Read()
    {
        while (ReadBlock() is { } block)
        {
            lock (_blocks)
            {
                while (_blocks.Count >= Blocks(Length) && !_isEnded)
                {
                    Monitor.Wait(_blocks);
                }

                if (_isEnded)
                {
                    return;
                }

                _blocks.Enqueue(block);
                if (_isCatchingUp)
                {
                    CatchUp();
                }

                Monitor.PulseAll(_blocks);
            }
        }

        lock (_blocks)
        {
            _isEnded = true;
            Monitor.PulseAll(_blocks);
        }
    }

    private void CatchUp()
    {
        while (_blocks.Count > Blocks(Behind))
        {
            _blocks.Dequeue();
            _skipped++;
        }

        _sinceLook++;
        _startedAt ??= _lookedAt = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_lookedAt);
        if (elapsed >= Look)
        {
            _isCatchingUp = _sinceLook > Blocks(elapsed * Burst) && Stopwatch.GetElapsedTime(_startedAt.Value) < CatchUpLimit;
            (_lookedAt, _sinceLook) = (Stopwatch.GetTimestamp(), 0);
        }

        _isCatchingUp &= _skipped < Blocks(MostSkipped);
    }

    private short[]? ReadBlock()
    {
        var block = new short[BlockLength];
        var bytes = MemoryMarshal.AsBytes(block.AsSpan());
        try
        {
            return _sound.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false) == bytes.Length ? block : null;
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException)
        {
            // Se ha cortado, o la hemos parado nosotros. Lo decide quien escucha.
            return null;
        }
    }
}
