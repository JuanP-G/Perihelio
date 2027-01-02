using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Alarms;
using Perihelio.Core.Audio;

namespace Perihelio.UI.ViewModels;

public sealed partial class AlarmEditViewModel : ObservableObject, IPage
{
    private readonly AlarmEngine _engine;
    private readonly Action _back;
    private readonly Action<AlarmEditViewModel> _chooseSound;
    private readonly Guid _id;
    private TimeOnly _time;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Sound))]
    private string? _tone;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Sound))]
    private string? _station;

    public AlarmEditViewModel(
        AlarmEngine engine, Alarm? alarm, TimeOnly now, Action<AlarmEditViewModel> chooseSound, Action back)
    {
        _engine = engine;
        _chooseSound = chooseSound;
        _back = back;
        (_tone, _station) = (alarm?.Tone, alarm?.Station);
        _id = alarm?.Id ?? Guid.NewGuid();
        _time = alarm?.Time ?? new TimeOnly(now.Hour, 0).AddHours(1);
        IsNew = alarm is null;

        var days = alarm?.Days ?? WeekDays.None;
        Days = [.. Texts.DayLetters.Select(day => new DayToggleViewModel(day.Day, day.Letter, days.HasFlag(day.Day)))];
        foreach (var day in Days)
        {
            day.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Repeats));
        }
    }

    public bool IsNew { get; }

    public string Title => IsNew ? "Alarma nueva" : "Cambiar alarma";

    public int Hour
    {
        get => _time.Hour;
        set => SetProperty(ref _time, new TimeOnly(value, _time.Minute));
    }

    public int Minute
    {
        get => _time.Minute;
        set => SetProperty(ref _time, new TimeOnly(_time.Hour, value));
    }

    public IReadOnlyList<DayToggleViewModel> Days { get; }

    /// <summary>Con días sueltos no se repiten las letras, que ya se ven marcadas en los botones.</summary>
    public string Repeats => Selected is WeekDays.None or WeekDays.All or WeekDays.Weekdays or WeekDays.Weekend
        ? Texts.Days(Selected)
        : "Cada semana";

    public string Sound => Station ?? AlarmTone.Find(Tone).Name;

    private WeekDays Selected =>
        Days.Where(day => day.IsOn).Aggregate(WeekDays.None, (all, day) => all | day.Day);

    [RelayCommand]
    private void ChooseSound() => _chooseSound(this);

    [RelayCommand]
    private void Save()
    {
        _engine.Save(new Alarm(_id, _time, Selected, Enabled: true) { Tone = Tone, Station = Station });
        _back();
    }

    [RelayCommand]
    private void Delete()
    {
        _engine.Delete(_id);
        _back();
    }

    [RelayCommand]
    private void Back() => _back();
}

public sealed partial class DayToggleViewModel(WeekDays day, string letter, bool isOn) : ObservableObject
{
    [ObservableProperty]
    private bool _isOn = isOn;

    public WeekDays Day => day;

    public string Letter => letter;
}
