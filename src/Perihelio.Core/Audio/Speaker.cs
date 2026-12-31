namespace Perihelio.Core.Audio;

/// <summary>
/// Un altavoz al que se le mandan muestras de 16 bits, en mono porque el reloj solo tiene uno.
/// </summary>
public interface ISpeaker
{
    const int SampleRate = 44100;

    /// <exception cref="SoundException">No hay salida de sonido.</exception>
    ISpeakerStream Open();
}

public interface ISpeakerStream : IDisposable
{
    /// <summary>Espera a que haya sitio, así que marca el ritmo de quien escribe.</summary>
    void Write(ReadOnlySpan<short> samples);
}

/// <summary>No se puede sonar. El mensaje se enseña en pantalla.</summary>
public sealed class SoundException(string message) : Exception(message);

public static class Volume
{
    /// <summary>El oído no es lineal: elevando al cuadrado, media barra suena a la mitad.</summary>
    public static void Apply(Span<short> samples, double level)
    {
        var gain = level * level;
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (short)(samples[i] * gain);
        }
    }
}
