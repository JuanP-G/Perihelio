using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Audio;
using Perihelio.Core.Radio;

namespace Perihelio.UI.ViewModels;

/// <summary>Con qué despierta una alarma. Los tonos se oyen al tocarlos.</summary>
public sealed partial class AlarmSoundViewModel : ObservableObject, IPage
{
    private readonly AlarmEditViewModel _alarm;
    private readonly Action<AlarmTone> _preview;
    private readonly Action _back;
    private readonly Action _search;

    public AlarmSoundViewModel(
        AlarmEditViewModel alarm, IEnumerable<Station> favorites, Action<AlarmTone> preview, Action search, Action back)
    {
        (_alarm, _preview, _search, _back) = (alarm, preview, search, back);
        Tones = [.. AlarmTone.All.Select(tone => new SoundRow(tone.Name, new RelayCommand(() => Choose(tone))))];

        // La elegida sale siempre, aunque no sea favorita.
        var chosen = Station.Find(alarm.Station);
        Stations = [.. favorites.Concat(chosen is null ? [] : [chosen]).Distinct()
            .Select(station => new SoundRow(station.Name, new RelayCommand(() => Choose(station))))];
        Mark();
    }

    public IReadOnlyList<SoundRow> Tones { get; }

    public IReadOnlyList<SoundRow> Stations { get; }

    private void Choose(AlarmTone tone)
    {
        (_alarm.Tone, _alarm.Station) = (tone.Name, null);
        Mark();
        _preview(tone);
    }

    private void Choose(Station station)
    {
        _alarm.Station = station.Name;
        Mark();
    }

    private void Mark()
    {
        foreach (var row in Tones)
        {
            row.IsChosen = _alarm.Station is null && row.Name == AlarmTone.Find(_alarm.Tone).Name;
        }

        foreach (var row in Stations)
        {
            row.IsChosen = row.Name == _alarm.Station;
        }

        OnPropertyChanged(nameof(Hint));
    }

    public string Hint => _alarm.Station is null ? "" : $"Si no conecta, suena {AlarmTone.Find(_alarm.Tone).Name}";

    [RelayCommand]
    private void Search() => _search();

    [RelayCommand]
    private void Back() => _back();
}

public sealed partial class SoundRow(string name, IRelayCommand choose) : ObservableObject
{
    [ObservableProperty]
    private bool _isChosen;

    public string Name => name;

    public IRelayCommand Choose => choose;
}
