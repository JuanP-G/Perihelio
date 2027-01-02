using Perihelio.Core.Audio;

namespace Perihelio.Core.Hardware;

public enum HardwareButton
{
    VolumeUp,
    VolumeDown,
    Mute,
}

/// <summary>
/// Todo lo que la interfaz necesita del aparato. En el PC lo simula Perihelio.Desktop y en el reloj
/// lo hace Perihelio.Device; la interfaz no cambia.
/// </summary>
public interface IClockHardware
{
    /// <summary>Luz de la habitación en los números del sensor (<see cref="RoomLight"/>), o null si no responde.</summary>
    double? Light { get; }

    /// <summary>
    /// Si la hora ya se ha comprobado por internet. El reloj no tiene batería: tras un corte de luz, la
    /// hora puede estar mal hasta que se conecte.
    /// </summary>
    bool IsTimeSynced { get; }

    event EventHandler? SensorsChanged;

    event EventHandler<HardwareButton>? ButtonPressed;

    /// <summary>Brillo de la pantalla, de 0 a 1.</summary>
    void SetBrightness(double level);

    /// <summary>Hace sonar un tono hasta que se pare. Si ya sonaba otro, lo cambia.</summary>
    void StartAlarm(AlarmTone tone, double volume);

    void StopAlarm();
}
