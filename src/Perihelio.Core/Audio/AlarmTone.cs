namespace Perihelio.Core.Audio;

/// <summary>
/// Un tono de alarma. Se genera aquí, sin archivos ni internet, para que suene siempre. Cada uno es un trozo que se repite.
/// </summary>
public sealed class AlarmTone
{
    private const double Rate = ISpeaker.SampleRate;

    private readonly Lazy<short[]> _samples;

    private AlarmTone(string name, double seconds, Action<double[]> play)
    {
        Name = name;
        _samples = new Lazy<short[]>(() => Create(seconds, play));
    }

    public static IReadOnlyList<AlarmTone> All { get; } =
    [
        new("Marimba", 2.6, sound => Notes(sound, Marimba, 0.22, 659.26, 830.61, 987.77, 1318.51)),
        new("Amanecer", 9, Dawn),
        new("Campanas", 5, sound => Notes(sound, Bell, 0.9, 659.26, 523.25, 587.33, 392)),
        new("Arpa", 4.4, sound => Notes(sound, Pluck, 0.17, 261.63, 329.63, 392, 493.88, 587.33, 783.99, 587.33, 493.88, 392, 329.63)),
        new("Caja de música", 4.2, sound => Notes(
            sound, MusicBox, 0.26, 1046.5, 1318.51, 1567.98, 1318.51, 1760, 1567.98, 1318.51, 1174.66, 1046.5)),
        new("Pájaros", 4.8, Birds),
        new("Despertador", 1.1, Beeps),
    ];

    public static AlarmTone Default => All[0];

    public string Name { get; }

    /// <summary>Tarda un momento la primera vez.</summary>
    public IReadOnlyList<short> Samples => _samples.Value;

    public static AlarmTone Find(string? name) => All.FirstOrDefault(tone => tone.Name == name) ?? Default;

    private static short[] Create(double seconds, Action<double[]> play)
    {
        var sound = new double[(int)(Rate * seconds)];
        play(sound);

        // Los últimos instantes bajan a cero para que la repetición no haga un chasquido.
        const int fade = 4000;
        for (var i = 0; i < fade; i++)
        {
            sound[^(i + 1)] *= i / (double)fade;
        }

        var peak = sound.Max(Math.Abs);
        return [.. sound.Select(sample => (short)(sample / peak * short.MaxValue * 0.9))];
    }

    private static void Notes(double[] sound, Action<double[], double, double> instrument, double between, params double[] notes)
    {
        for (var n = 0; n < notes.Length; n++)
        {
            instrument(sound, n * between, notes[n]);
        }
    }

    private static void Marimba(double[] sound, double start, double note)
    {
        Wave(sound, start, note, 1, 4.5);
        Wave(sound, start, note * 3.93, 0.25, 16);
    }

    /// <summary>Lo que hace que suene a campana es que sus notas de dentro no casan del todo.</summary>
    private static void Bell(double[] sound, double start, double note)
    {
        Wave(sound, start, note, 1, 1.3);
        Wave(sound, start, note * 2, 0.6, 1.8);
        Wave(sound, start, note * 2.76, 0.4, 2.8);
        Wave(sound, start, note * 5.4, 0.2, 6);
    }

    private static void Pluck(double[] sound, double start, double note)
    {
        for (var harmonic = 1; harmonic <= 5; harmonic++)
        {
            Wave(sound, start, note * harmonic, 1.0 / (harmonic * harmonic), 1.5 + harmonic);
        }
    }

    private static void MusicBox(double[] sound, double start, double note)
    {
        Wave(sound, start, note, 1, 3);
        Wave(sound, start, note * 6.27, 0.15, 14);
    }

    /// <summary>Un acorde que va entrando despacio y unas notas por encima.</summary>
    private static void Dawn(double[] sound)
    {
        double[] chord = [261.63, 329.63, 392, 493.88];
        for (var n = 0; n < chord.Length; n++)
        {
            // Dos casi iguales, que juntas suenan más anchas.
            Wave(sound, n * 0.7, chord[n], 0.5, 0.35, attack: 2.2);
            Wave(sound, n * 0.7, chord[n] * 1.003, 0.5, 0.35, attack: 2.2);
        }

        double[] above = [783.99, 987.77, 1174.66, 987.77];
        for (var n = 0; n < above.Length; n++)
        {
            Bell(sound, 3.6 + (n * 0.9), above[n]);
        }
    }

    private static void Birds(double[] sound)
    {
        (double Start, double From, double To, int Times)[] songs =
            [(0, 3200, 4300, 3), (1.1, 2500, 3100, 2), (1.9, 4100, 3300, 5), (3.3, 2700, 3900, 4)];
        foreach (var (start, from, to, times) in songs)
        {
            for (var n = 0; n < times; n++)
            {
                Chirp(sound, start + (n * 0.16), from, to);
            }
        }
    }

    private static void Chirp(double[] sound, double start, double from, double to)
    {
        const double length = 0.11;
        var (first, count, phase) = ((int)(start * Rate), (int)(length * Rate), 0.0);
        for (var i = 0; i < count && first + i < sound.Length; i++)
        {
            var done = i / (double)count;
            phase += Math.Tau * (from + ((to - from) * done)) / Rate;
            sound[first + i] += Math.Sin(phase) * Math.Sin(Math.PI * done);
        }
    }

    /// <summary>Los cuatro pitidos de un despertador digital.</summary>
    private static void Beeps(double[] sound)
    {
        for (var n = 0; n < 4; n++)
        {
            for (var harmonic = 1; harmonic <= 5; harmonic += 2)
            {
                Wave(sound, n * 0.14, 1000 * harmonic, 1.0 / harmonic, 0, length: 0.08);
            }
        }
    }

    /// <param name="fading">Lo deprisa que se apaga.</param>
    private static void Wave(
        double[] sound, double start, double frequency, double strength, double fading, double attack = 0.006, double length = 60)
    {
        var first = (int)(start * Rate);
        for (var i = first; i < sound.Length; i++)
        {
            var t = (i - first) / Rate;
            var left = length - t;
            var level = strength * Math.Exp(-t * fading) * Math.Min(1, t / attack) * Math.Min(1, left / 0.006);

            // Lo que ya no se oye no se calcula: el reloj es lento.
            if (left <= 0 || (t > attack && level < 0.0005))
            {
                return;
            }

            sound[i] += level * Math.Sin(Math.Tau * frequency * t);
        }
    }
}
