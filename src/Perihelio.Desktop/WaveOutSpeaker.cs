using System.Runtime.InteropServices;
using Perihelio.Core.Audio;

namespace Perihelio.Desktop;

/// <summary>
/// El altavoz del PC, con la función de sonido de siempre de Windows (waveOut). Solo es para el simulador;
/// en el reloj irá otro <see cref="ISpeaker"/>.
/// </summary>
public sealed partial class WaveOutSpeaker : ISpeaker
{
    public ISpeakerStream Open() => OperatingSystem.IsWindows()
        ? new Output()
        : throw new SoundException("El simulador solo suena en Windows");

    /// <summary>
    /// Reparte las muestras entre varios trozos de memoria que Windows va tocando en orden. Escribir espera
    /// a que quede uno libre.
    /// </summary>
    private sealed partial class Output : ISpeakerStream
    {
        private const int Blocks = 6;
        private const int BlockBytes = 4096;
        private const int CallbackEvent = 0x50000;
        private const uint DefaultDevice = uint.MaxValue;
        private const int Done = 1;

        private static readonly int HeaderBytes = Marshal.SizeOf<Header>();
        private static readonly int FlagsOffset = (int)Marshal.OffsetOf<Header>(nameof(Header.Flags));

        private readonly AutoResetEvent _blockFree = new(false);
        private readonly nint _memory = Marshal.AllocHGlobal(Blocks * (HeaderBytes + BlockBytes));
        private readonly nint _device;
        private int _next;

        public Output()
        {
            var format = new Format
            {
                Tag = 1,
                Channels = 1,
                SamplesPerSecond = ISpeaker.SampleRate,
                BytesPerSecond = ISpeaker.SampleRate * 2,
                BlockAlign = 2,
                BitsPerSample = 16,
            };
            if (waveOutOpen(out _device, DefaultDevice, format, _blockFree.SafeWaitHandle, 0, CallbackEvent) != 0)
            {
                Marshal.FreeHGlobal(_memory);
                _blockFree.Dispose();
                throw new SoundException("No hay altavoz");
            }

            for (var i = 0; i < Blocks; i++)
            {
                // Se marcan como terminados para que el primer uso no espere.
                Marshal.StructureToPtr(new Header { Data = DataAt(i), Length = BlockBytes }, HeaderAt(i), false);
                waveOutPrepareHeader(_device, HeaderAt(i), HeaderBytes);
                Marshal.WriteInt32(HeaderAt(i), FlagsOffset, Marshal.ReadInt32(HeaderAt(i), FlagsOffset) | Done);
            }
        }

        public void Write(ReadOnlySpan<short> samples)
        {
            var bytes = MemoryMarshal.AsBytes(samples);
            while (!bytes.IsEmpty)
            {
                var header = HeaderAt(_next);
                while ((Marshal.ReadInt32(header, FlagsOffset) & Done) == 0)
                {
                    // El límite es por si se desenchufan los auriculares y Windows deja de avisar.
                    if (!_blockFree.WaitOne(TimeSpan.FromSeconds(2)))
                    {
                        throw new SoundException("El altavoz no responde");
                    }
                }

                var part = bytes[..Math.Min(bytes.Length, BlockBytes)].ToArray();
                Marshal.Copy(part, 0, DataAt(_next), part.Length);
                Marshal.WriteInt32(header, IntPtr.Size, part.Length);
                Marshal.WriteInt32(header, FlagsOffset, Marshal.ReadInt32(header, FlagsOffset) & ~Done);
                if (waveOutWrite(_device, header, HeaderBytes) != 0)
                {
                    throw new SoundException("El altavoz no responde");
                }

                bytes = bytes[part.Length..];
                _next = (_next + 1) % Blocks;
            }
        }

        public void Dispose()
        {
            // Corta lo que quede por sonar y devuelve los trozos, para poder soltar la memoria.
            waveOutReset(_device);
            for (var i = 0; i < Blocks; i++)
            {
                waveOutUnprepareHeader(_device, HeaderAt(i), HeaderBytes);
            }

            waveOutClose(_device);
            Marshal.FreeHGlobal(_memory);
            _blockFree.Dispose();
        }

        private nint HeaderAt(int block) => _memory + (block * HeaderBytes);

        private nint DataAt(int block) => _memory + (Blocks * HeaderBytes) + (block * BlockBytes);

        [LibraryImport("winmm.dll")]
        private static partial int waveOutOpen(
            out nint device, uint id, in Format format, SafeHandle callback, nint instance, int flags);

        [LibraryImport("winmm.dll")]
        private static partial int waveOutPrepareHeader(nint device, nint header, int size);

        [LibraryImport("winmm.dll")]
        private static partial int waveOutUnprepareHeader(nint device, nint header, int size);

        [LibraryImport("winmm.dll")]
        private static partial int waveOutWrite(nint device, nint header, int size);

        [LibraryImport("winmm.dll")]
        private static partial int waveOutReset(nint device);

        [LibraryImport("winmm.dll")]
        private static partial int waveOutClose(nint device);

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct Format
        {
            public short Tag;
            public short Channels;
            public int SamplesPerSecond;
            public int BytesPerSecond;
            public short BlockAlign;
            public short BitsPerSample;
            public short ExtraBytes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public nint Data;
            public int Length;
            public int Recorded;
            public nint User;
            public int Flags;
            public int Loops;
            public nint Next;
            public nint Reserved;
        }
    }
}
