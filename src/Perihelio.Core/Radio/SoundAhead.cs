using System.Runtime.InteropServices;
using Perihelio.Core.Audio;

namespace Perihelio.Core.Radio;

/// <summary>
/// Lee una emisión por adelantado en un hilo aparte. Muchas emisoras llegan en trozos de 10 segundos: sin esta reserva, con un
/// wifi flojo se callan cada 10 segundos, lo que tarde en bajar el siguiente.
/// </summary>
public sealed class SoundAhead : IDisposable
{
    public const int BlockLength = 2048;

    /// <summary>Lo que se guarda como mucho. Son menos de 2 MB.</summary>
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(20);

    /// <summary>Si se vacía, lo que se junta antes de seguir: mejor una pausa que muchas seguidas.</summary>
    public static readonly TimeSpan Refill = TimeSpan.FromSeconds(3);

    private readonly Stream _sound;
    private readonly Queue<short[]> _blocks = new();
    private bool _isEnded;
    private bool _hasStarted;

    public SoundAhead(Stream sound)
    {
        _sound = sound;
        new Thread(Read) { IsBackground = true, Name = "Radio, lectura" }.Start();
    }

    private static int Blocks(TimeSpan length) => (int)(length.TotalSeconds * ISpeaker.SampleRate / BlockLength);

    /// <summary>Espera al siguiente bloque. Es null cuando la emisión se ha acabado y ya no queda nada guardado.</summary>
    public short[]? Next()
    {
        lock (_blocks)
        {
            if (_blocks.Count == 0)
            {
                var enough = _hasStarted ? Blocks(Refill) : 1;
                while (_blocks.Count < enough && !_isEnded)
                {
                    Monitor.Wait(_blocks);
                }
            }

            _hasStarted = true;
            var block = _blocks.TryDequeue(out var next) ? next : null;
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
                Monitor.PulseAll(_blocks);
            }
        }

        lock (_blocks)
        {
            _isEnded = true;
            Monitor.PulseAll(_blocks);
        }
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
