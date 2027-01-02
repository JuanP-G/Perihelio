using System.ComponentModel;
using System.Diagnostics;
using Perihelio.Core.Audio;

namespace Perihelio.Core.Radio;

/// <summary>
/// Descodifica con el programa ffmpeg, que entiende los formatos de todas las cadenas. Va en un proceso
/// aparte: si una emisión lo hace fallar, el reloj sigue.
/// </summary>
public sealed class FfmpegDecoder : IStreamDecoder
{
    public Stream Open(Uri stream)
    {
        var start = new ProcessStartInfo("ffmpeg")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        string[] arguments =
        [
            "-nostdin", "-v", "quiet",
            // Solo red: una lista de emisión no puede pedirle que abra archivos del aparato.
            "-protocol_whitelist", "http,https,tls,tcp,crypto",
            "-rw_timeout", "15000000",
            // Empieza dos trozos antes del final, y no tres: diez segundos menos de retraso, y aún queda uno de margen.
            .. stream.IsInPieces() ? ["-live_start_index", "-2"] : Array.Empty<string>(),
            "-i", stream.AbsoluteUri,
            "-vn", "-f", "s16le", "-ac", "1", "-ar", ISpeaker.SampleRate.ToString(), "-",
        ];
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            return new ProcessOutput(Process.Start(start)!);
        }
        catch (Win32Exception)
        {
            throw new SoundException("Falta el programa ffmpeg");
        }
    }

    /// <summary>La salida del proceso. Al cerrarla se acaba el proceso, y con él cualquier lectura a medias.</summary>
    private sealed class ProcessOutput(Process process) : Stream
    {
        private readonly Stream _output = process.StandardOutput.BaseStream;
        private int _closed;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => _output.Read(buffer, offset, count);

        public override int Read(Span<byte> buffer) => _output.Read(buffer);

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing && Interlocked.Exchange(ref _closed, 1) == 0)
            {
                try
                {
                    process.Kill();
                }
                catch (Exception error) when (error is InvalidOperationException or Win32Exception)
                {
                    // Ya había terminado.
                }

                process.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
