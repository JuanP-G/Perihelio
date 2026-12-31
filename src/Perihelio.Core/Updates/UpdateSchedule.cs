using Perihelio.Core.Alarms;
using Perihelio.Core.Hardware;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;

namespace Perihelio.Core.Updates;

/// <summary>
/// Cuándo se busca, se instala y se reinicia. Sola, de madrugada; a mano, cuando se pida. Nunca reinicia con la
/// radio puesta ni con una alarma sonando o a punto de sonar.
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

    private readonly long _startedAt = time.GetTimestamp();
    private DateOnly? _checkedOn;
    private bool _isConfirmed;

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
            if (IsQuiet(now, RestartMargin))
            {
                preferences.SaveNow();
                updater.Restart();
            }
        }
        else if (preferences.Current.AutoUpdate && hardware.IsTimeSynced
            && TimeOnly.FromDateTime(now.DateTime).IsBetween(From, Until))
        {
            CheckOrInstall(now);
        }
    }

    private void CheckOrInstall(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.DateTime);
        if (_checkedOn != today && updater.State is UpdateState.NotChecked or UpdateState.UpToDate
            or UpdateState.Failed or UpdateState.InstallFailed or UpdateState.Discarded)
        {
            _checkedOn = today;
            updater.Check();
        }
        else if (updater.State == UpdateState.Available && IsQuiet(now, InstallMargin))
        {
            updater.Install();
        }
    }

    private bool IsQuiet(DateTimeOffset now, TimeSpan margin) =>
        radio.State is RadioState.Stopped or RadioState.Failed
        && !alarms.IsRinging
        && !(alarms.NextRing - now < margin);
}
