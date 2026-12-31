namespace Perihelio.Core.Radio;

/// <summary>Apaga la radio al cabo de un rato, para dormirse con ella puesta.</summary>
public sealed class SleepTimer(TimeProvider time, IRadio radio)
{
    public static readonly IReadOnlyList<int> Choices = [15, 30, 45, 60, 90, 120];

    private int _minutes;
    private long _startedAt;

    /// <summary>A qué hora se apaga, si está puesto.</summary>
    public DateTimeOffset? EndsAt { get; private set; }

    /// <param name="minutes">0 para quitarlo.</param>
    public void Set(int minutes)
    {
        (_minutes, _startedAt) = (minutes, time.GetTimestamp());
        EndsAt = minutes > 0 ? time.GetLocalNow().AddMinutes(minutes) : null;
    }

    public void Tick()
    {
        if (radio.State is RadioState.Stopped or RadioState.Failed)
        {
            Set(0);
        }
        else if (_minutes > 0 && time.GetElapsedTime(_startedAt).TotalMinutes >= _minutes)
        {
            Set(0);
            radio.Stop();
        }
    }
}
