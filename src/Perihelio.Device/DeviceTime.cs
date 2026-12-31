namespace Perihelio.Device;

/// <summary>
/// La hora del reloj. Un Linux recién instalado viene con la hora universal, y las alarmas sonarían una o dos horas
/// tarde: mientras no se elija otra zona en /etc/localtime, es la de la península.
/// </summary>
public sealed class DeviceTime : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone { get; } = Choose(TimeZoneInfo.Local);

    public static TimeZoneInfo Choose(TimeZoneInfo system) =>
        system is { SupportsDaylightSavingTime: false, BaseUtcOffset.Ticks: 0 }
        && TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Madrid", out var spain)
            ? spain
            : system;
}
