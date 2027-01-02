using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Alarms;

namespace Perihelio.UI.ViewModels;

public sealed partial class AlarmListViewModel(AlarmEngine engine, Action back, Action<Alarm?> edit) : ObservableObject, IPage
{
    public IReadOnlyList<AlarmRowViewModel> Rows { get; } =
        [.. engine.Alarms.Select(alarm => new AlarmRowViewModel(engine, alarm, edit))];

    public bool IsEmpty => Rows.Count == 0;

    public bool IsSnoozed => engine.SnoozedUntil is not null;

    [RelayCommand]
    private void Back() => back();

    [RelayCommand]
    private void New() => edit(null);

    [RelayCommand]
    private void CancelSnooze()
    {
        engine.Stop();
        OnPropertyChanged(nameof(IsSnoozed));
    }
}

public sealed partial class AlarmRowViewModel(AlarmEngine engine, Alarm alarm, Action<Alarm?> edit) : ObservableObject
{
    private Alarm _alarm = alarm;

    public string Time => Texts.Time(_alarm.Time);

    public string Days => _alarm.Station is { } station ? $"{Texts.Days(_alarm.Days)} · {station}" : Texts.Days(_alarm.Days);

    public bool Enabled
    {
        get => _alarm.Enabled;
        set
        {
            if (value == _alarm.Enabled)
            {
                return;
            }

            _alarm = _alarm with { Enabled = value };
            engine.Save(_alarm);
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private void Edit() => edit(_alarm);
}
