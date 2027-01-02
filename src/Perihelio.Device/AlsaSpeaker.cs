using System.Runtime.InteropServices;
using Perihelio.Core.Audio;

namespace Perihelio.Device;

/// <summary>
/// El altavoz, con el sonido de siempre de Linux (ALSA). Usa la salida «default», que se adapta a lo que admita. El núcleo
/// original no sabe mezclar dos sonidos: si está ocupada se dice en vez de esperar, y la alarma lo intenta otra vez.
/// </summary>
public sealed partial class AlsaSpeaker : ISpeaker
{
    public ISpeakerStream Open()
    {
        try
        {
            return new Output();
        }
        catch (DllNotFoundException)
        {
            throw new SoundException("Falta el sonido del sistema");
        }
    }

    private sealed partial class Output : ISpeakerStream
    {
        private const string Alsa = "libasound.so.2";
        private const int Playback = 0;
        private const int DoNotWait = 1;
        private const int Signed16 = 2;
        private const int Interleaved = 3;
        private const uint Channels = 1;
        private const uint BufferMicroseconds = 200_000;

        private readonly nint _device;
        private bool _isClosed;

        public Output()
        {
            if (snd_pcm_open(out _device, "default", Playback, DoNotWait) < 0)
            {
                throw new SoundException("No hay altavoz");
            }

            // No esperar era solo para abrirla: al escribir, la espera es la que marca el ritmo.
            if (snd_pcm_nonblock(_device, 0) < 0
                || snd_pcm_set_params(_device, Signed16, Interleaved, Channels, ISpeaker.SampleRate, 1, BufferMicroseconds) < 0)
            {
                Dispose();
                throw new SoundException("El altavoz no admite este sonido");
            }
        }

        public void Write(ReadOnlySpan<short> samples)
        {
            while (!samples.IsEmpty)
            {
                var written = snd_pcm_writei(_device, samples, (nuint)samples.Length);
                if (written < 0)
                {
                    // Lo normal es que se haya quedado un momento sin muestras: se prepara otra vez y se sigue.
                    if (snd_pcm_recover(_device, (int)written, 1) < 0)
                    {
                        throw new SoundException("El altavoz no responde");
                    }

                    continue;
                }

                samples = samples[(int)written..];
            }
        }

        public void Dispose()
        {
            if (!_isClosed)
            {
                _isClosed = true;
                _ = snd_pcm_drop(_device);
                _ = snd_pcm_close(_device);
            }
        }

        [LibraryImport(Alsa, StringMarshalling = StringMarshalling.Utf8)]
        private static partial int snd_pcm_open(out nint device, string name, int direction, int mode);

        [LibraryImport(Alsa)]
        private static partial int snd_pcm_nonblock(nint device, int doNotWait);

        [LibraryImport(Alsa)]
        private static partial int snd_pcm_set_params(
            nint device, int format, int access, uint channels, uint rate, int resample, uint latency);

        [LibraryImport(Alsa)]
        private static partial nint snd_pcm_writei(nint device, ReadOnlySpan<short> samples, nuint count);

        [LibraryImport(Alsa)]
        private static partial int snd_pcm_recover(nint device, int error, int silent);

        [LibraryImport(Alsa)]
        private static partial int snd_pcm_drop(nint device);

        [LibraryImport(Alsa)]
        private static partial int snd_pcm_close(nint device);
    }
}
