using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Alarms;
using Perihelio.Core.Weather;

namespace Perihelio.UI.ViewModels;

public sealed partial class HomeViewModel(Action showAlarms, Action showCities, Action showRadio) : ObservableObject
{
    [ObservableProperty]
    private string _time = "";

    [ObservableProperty]
    private string _weekDay = "";

    [ObservableProperty]
    private string _date = "";

    /// <summary>La próxima alarma, o vacío si no hay.</summary>
    [ObservableProperty]
    private string _nextAlarm = "";

    /// <summary>Los grados, o qué falta para poder enseñarlos.</summary>
    [ObservableProperty]
    private string _weather = "";

    [ObservableProperty]
    private Geometry? _weatherIcon;

    /// <summary>La línea de debajo de la hora: cómo está el cielo, o un aviso más importante.</summary>
    [ObservableProperty]
    private string _status = "";

    [ObservableProperty]
    private Scene? _scene;

    /// <summary>La emisora puesta, o vacío.</summary>
    [ObservableProperty]
    private string _nowPlaying = "";

    /// <summary>El panel tapa la hora.</summary>
    [ObservableProperty]
    private bool _isCovered;

    /// <summary>Se llama cada segundo, pero solo avisa de lo que cambia: si no, se redibujaría todo.</summary>
    public void Update(DateTimeOffset now, bool isTimeSynced, AlarmEngine engine, TimeZoneInfo zone, IWeather weather, Scene scene)
    {
        Time = Texts.Time(TimeOnly.FromDateTime(now.DateTime));
        WeekDay = Texts.WeekDay(now);
        Date = Texts.Date(now);
        Scene = scene;

        NextAlarm = engine.NextRing is { } next ? Texts.NextAlarm(TimeZoneInfo.ConvertTime(next, zone), now) : "";

        var report = weather.Report;
        WeatherIcon = report is null ? null : Icons.For(report.Sky, report.IsDay);
        Weather = report is not null ? Texts.Degrees(report.Temperature) : weather.City?.Name ?? "Elige ciudad";

        Status = !isTimeSynced ? "Hora sin comprobar"
            : engine.SnoozedUntil is not null ? "Alarma pospuesta"
            : report is not null ? Texts.SkyName(report.Sky, report.IsDay)
            : weather.City is not null ? "Sin datos del tiempo" : "";
    }

    [RelayCommand]
    private void OpenAlarms() => showAlarms();

    [RelayCommand]
    private void OpenCities() => showCities();

    [RelayCommand]
    private void OpenRadio() => showRadio();
}
