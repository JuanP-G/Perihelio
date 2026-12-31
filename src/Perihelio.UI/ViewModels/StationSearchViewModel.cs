using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Radio;
using Perihelio.UI.Controls;

namespace Perihelio.UI.ViewModels;

/// <summary>Buscar una emisora escribiendo. Enseña las que mejor encajan; con más letras, quedan menos.</summary>
public sealed partial class StationSearchViewModel(Action<Station> play, Action back) : ObservableObject, IPage
{
    /// <summary>Las que caben encima del teclado.</summary>
    private const int Shown = 4;
    private const int Longest = 24;

    [ObservableProperty]
    private string _text = "";

    [ObservableProperty]
    private string _hint = $"{Station.All.Count} emisoras";

    [ObservableProperty]
    private IReadOnlyList<StationRow> _found = [];

    [RelayCommand]
    private void Press(string key)
    {
        Text = key switch
        {
            TouchKeyboard.Erase => Text.Length > 0 ? Text[..^1] : "",
            _ when Text.Length < Longest => (Text + key).TrimStart(),
            _ => Text,
        };
        List<Station> found = [.. Station.Search(Text)];
        Found = [.. found.Take(Shown).Select(station => new StationRow(station, station.Detail, new RelayCommand(() => play(station))))];
        Hint = (Text.Length, found.Count) switch
        {
            (0, _) => $"{Station.All.Count} emisoras",
            (_, 0) => "Ninguna se llama así",
            (_, > Shown) => $"{found.Count} encajan: sigue escribiendo",
            _ => "",
        };
    }

    [RelayCommand]
    private void Back() => back();
}
