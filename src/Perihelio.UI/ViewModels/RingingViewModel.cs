using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Alarms;

namespace Perihelio.UI.ViewModels;

public sealed partial class RingingViewModel : ObservableObject
{
    private readonly AlarmEngine _engine;

    [ObservableProperty]
    private string _time = "";

    public RingingViewModel(AlarmEngine engine, DateTimeOffset now)
    {
        _engine = engine;
        Update(now);
    }

    public string SnoozeText { get; } = $"Posponer {AlarmEngine.SnoozeLength.TotalMinutes:0} min";

    public void Update(DateTimeOffset now) => Time = Texts.Time(TimeOnly.FromDateTime(now.DateTime));

    [RelayCommand]
    private void Snooze() => _engine.Snooze();

    [RelayCommand]
    private void Stop() => _engine.Stop();
}
