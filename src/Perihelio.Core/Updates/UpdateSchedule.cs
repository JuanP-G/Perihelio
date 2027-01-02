using Perihelio.Core.Alarms;
using Perihelio.Core.Hardware;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;

namespace Perihelio.Core.Updates;

/// <summary>Por qué todavía no se ha reiniciado con la versión instalada.</summary>
public enum RestartWait
{
    None,

    /// <summary>Está puesta la radio. Si se pide a mano, se apaga.</summary>
    Radio,

    /// <summary>Suena una alarma o falta poco para la siguiente. Ni a mano se reinicia.</summary>
    Alarm,
}

/// <summary>
/// Cuándo se busca, se instala y se reinicia. Buscar, varias veces al día. Instalar, sola de madrugada o a mano cuando se
/// pida. Nunca reinicia por su cuenta con la radio puesta, ni de ninguna forma con una alarma sonando o a punto de sonar.
/// </summary>
public sealed class UpdateSchedule(
    TimeProvider time, IUpdater updater, Preferences preferences, AlarmEngine alarms, IRadio radio, IClockHardware hardware)
{
    public static readonly TimeOnly From = new(3, 0);
    public static readonly TimeOnly Until = new(5, 0);

    /// <summary>Para instalarla sola, tiempo libre que tiene que quedar hasta la próxima alarma.</summary>
    public static readonly TimeSpan InstallMargin = TimeSpan.FromHours(1);

    /// <summary>Para reiniciar. Da tiempo a volver a la versión anterior si la nueva no arranca.</summary>
    public static readonly TimeSpan RestartMargin = TimeSpan.FromMinutes(15);

    /// <summary>Si una versión nueva aguanta este tiempo, se queda.</summary>
    public static readonly TimeSpan TrialLength = TimeSpan.FromMinutes(1);

    /// <summary>Cada cuánto se mira si hay otra. Es un archivo de medio kilobyte.</summary>
    public static readonly TimeSpan CheckEvery = TimeSpan.FromHours(6);

    private readonly long _startedAt = time.GetTimestamp();
    private DateOnly? _checkedOn;
    private long? _checkedAt;
    private bool _isConfirmed;

    public RestartWait Wait =>
        IsAlarmNear(time.GetLocalNow(), RestartMargin) ? RestartWait.Alarm
        : radio.State is RadioState.Stopped or RadioState.Failed ? RestartWait.None
        : RestartWait.Radio;

    /// <summary>Reinicia ya, a mano. Con la radio puesta la apaga; con una alarma cerca no hace nada.</summary>
    public void RestartNow()
    {
        if (updater.State == UpdateState.Installed && Wait != RestartWait.Alarm)
        {
            radio.Stop();
            preferences.SaveNow();
            updater.Restart();
        }
    }

    public void Tick()
    {
        if (!_isConfirmed && time.GetElapsedTime(_startedAt) >= TrialLength)
        {
            _isConfirmed = true;
            updater.Confirm();
        }

        var now = time.GetLocalNow();
        if (updater.State == UpdateState.Installed)
        {
            if (Wait == RestartWait.None)
            {
                RestartNow();
            }
        }
        else if (preferences.Current.AutoUpdate && hardware.IsTimeSynced
            && TimeOnly.FromDateTime(now.DateTime).IsBetween(From, Until))
        {
            CheckOrInstall(now);
        }
        else if (_isConfirmed && hardware.IsTimeSynced && CanCheck
            && (_checkedAt is not { } checkedAt || time.GetElapsedTime(checkedAt) >= CheckEvery))
        {
            Check();
        }
    }

    private bool CanCheck => updater.State is UpdateState.NotChecked or UpdateState.UpToDate
        or UpdateState.Failed or UpdateState.InstallFailed or UpdateState.Discarded;

    private void Check()
    {
        _checkedAt = time.GetTimestamp();
        updater.Check();
    }

    private void CheckOrInstall(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.DateTime);
        if (_checkedOn != today && CanCheck)
        {
            _checkedOn = today;
            Check();
        }
        else if (updater.State == UpdateState.Available && IsQuiet(now, InstallMargin))
        {
            updater.Install();
        }
    }

    private bool IsQuiet(DateTimeOffset now, TimeSpan margin) =>
        radio.State is RadioState.Stopped or RadioState.Failed
        && !IsAlarmNear(now, margin);

    private bool IsAlarmNear(DateTimeOffset now, TimeSpan margin) => alarms.IsRinging || alarms.NextRing - now < margin;
}
