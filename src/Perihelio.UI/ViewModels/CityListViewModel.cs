using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Weather;

namespace Perihelio.UI.ViewModels;

public sealed partial class CityListViewModel(IWeather weather, Action back) : ObservableObject, IPage
{
    public IReadOnlyList<CityRow> Cities { get; } =
        [.. City.All.Select(city => new CityRow(city.Name, city == weather.City, new RelayCommand(() =>
        {
            weather.Choose(city);
            back();
        })))];

    [RelayCommand]
    private void Back() => back();
}

public sealed record CityRow(string Name, bool IsChosen, IRelayCommand Choose);
