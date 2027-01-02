using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Weather;

namespace Perihelio.UI.ViewModels;

/// <summary>El tiempo de las próximas horas y de los próximos días.</summary>
public sealed partial class WeatherViewModel : ObservableObject, IPage
{
    /// <summary>Dos filas de ocho: a las ocho de la mañana llegan a la medianoche.</summary>
    private const int MostHours = 16;

    /// <summary>Con menos no merece la pena enseñarla.</summary>
    private const int LeastRain = 10;

    private readonly IWeather _weather;
    private readonly TimeProvider _time;
    private readonly Action _back;
    private readonly Action _showCities;

    [ObservableProperty]
    private IReadOnlyList<HourCell> _hours = [];

    [ObservableProperty]
    private IReadOnlyList<DayRow> _days = [];

    /// <summary>Por qué no hay nada que enseñar, o vacío.</summary>
    [ObservableProperty]
    private string _problem = "";

    public WeatherViewModel(IWeather weather, TimeProvider time, Action back, Action showCities)
    {
        (_weather, _time, _back, _showCities) = (weather, time, back, showCities);
        Update();
    }

    public string City => _weather.City?.Name ?? "";

    public void Update()
    {
        var now = _time.GetUtcNow();
        var forecast = _weather.Report?.Forecast;
        Hours = forecast is null ? [] : [.. forecast.Hours
            .Where(hour => hour.Start.AddHours(1) > now)
            .Take(MostHours)
            .Select(hour => new HourCell(
                hour.Start <= now ? "Ahora" : Texts.Time(TimeOnly.FromDateTime(hour.Start.DateTime)),
                Icons.For(hour.Sky, hour.IsDay), Texts.Degrees(hour.Temperature), Rain(hour.Rain)))];

        // El día de hoy allí, que en Canarias empieza una hora más tarde.
        var today = forecast is null ? default : DateOnly.FromDateTime(now.ToOffset(forecast.Offset).DateTime);
        Days = forecast is null ? [] : [.. forecast.Days
            .Where(day => day.Date >= today)
            .Select(day => new DayRow(
                day.Date == today ? "Hoy" : day.Date == today.AddDays(1) ? "Mañana" : Texts.WeekDay(day.Date.DayOfWeek),
                Icons.For(day.Sky, isDay: true), Rain(day.Rain), Texts.Degrees(day.Lowest), Texts.Degrees(day.Highest)))];
        Problem = Hours.Count > 0 || Days.Count > 0 ? "" : "Sin datos del tiempo";
    }

    private static string Rain(int percent) => percent >= LeastRain ? $"{percent} %" : "";

    [RelayCommand]
    private void ChooseCity() => _showCities();

    [RelayCommand]
    private void Back() => _back();
}

public sealed record HourCell(string Time, Geometry Icon, string Degrees, string Rain);

public sealed record DayRow(string Name, Geometry Icon, string Rain, string Lowest, string Highest);
