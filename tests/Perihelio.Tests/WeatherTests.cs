using System.Text;
using System.Text.Json;
using Perihelio.Core.Weather;

namespace Perihelio.Tests;

public sealed class WeatherTests
{
    private static readonly City Soria = City.All.First(city => city.Name == "Soria");
    private static readonly City Lugo = City.All.First(city => city.Name == "Lugo");

    private readonly ManualTime _time = ManualTime.At(2026, 12, 31, 12, 0);
    private readonly Source _source;

    public WeatherTests() => _source = new Source(_time);

    [Fact]
    public void Real_answer_is_understood()
    {
        // Respuesta de open-meteo.com del 31 de diciembre de 2026, recortada.
        const string json = """
            {"latitude":48.85,"current_units":{"temperature_2m":"C"},
             "current":{"time":"2026-12-31T14:15","interval":900,"temperature_2m":8.0,"weather_code":80,"is_day":1}}
            """;
        var report = OpenMeteo.Parse(Encoding.UTF8.GetBytes(json), _time.Now);
        Assert.Equal(new WeatherReport(8, Sky.Rain, true, _time.Now), report);
    }

    [Fact]
    public void Forecast_is_understood_and_a_gap_only_loses_that_hour()
    {
        // Respuesta de open-meteo.com del 2 de enero de 2027, recortada y con un hueco puesto a mano.
        const string json = """
            {"utc_offset_seconds":3600,
             "current":{"temperature_2m":11.7,"weather_code":3,"is_day":1},
             "hourly":{"time":["2027-01-02T16:00","2027-01-02T17:00","2027-01-02T18:00"],"temperature_2m":[11.7,null,11.1],
              "weather_code":[2,3,61],"is_day":[1,1,0],"precipitation_probability":[0,38,70]},
             "daily":{"time":["2027-01-02"],"temperature_2m_min":[5.9],"temperature_2m_max":[11.9],"weather_code":[61],
              "precipitation_probability_max":[null]}}
            """;
        var forecast = OpenMeteo.Parse(Encoding.UTF8.GetBytes(json), _time.Now).Forecast!;
        var hour = TimeSpan.FromHours(1);
        Assert.Equal(
            [new(new(2027, 1, 2, 16, 0, 0, hour), 11.7, Sky.PartlyCloudy, true, 0), new(new(2027, 1, 2, 18, 0, 0, hour), 11.1, Sky.Rain, false, 70)],
            forecast.Hours);
        Assert.Equal([new DayForecast(new(2027, 1, 2), 5.9, 11.9, Sky.Rain, 0)], forecast.Days);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"current\":{\"temperature_2m\":8.0}}")]
    [InlineData("{\"error\":true,\"reason\":\"...\"}")]
    public void Incomplete_answer_is_an_error_and_not_zero_degrees(string json) =>
        Assert.Throws<JsonException>(() => OpenMeteo.Parse(Encoding.UTF8.GetBytes(json), _time.Now));

    [Theory]
    [InlineData(0, Sky.Clear)]
    [InlineData(2, Sky.PartlyCloudy)]
    [InlineData(3, Sky.Cloudy)]
    [InlineData(45, Sky.Fog)]
    [InlineData(55, Sky.Drizzle)]
    [InlineData(65, Sky.Rain)]
    [InlineData(75, Sky.Snow)]
    [InlineData(81, Sky.Rain)]
    [InlineData(86, Sky.Snow)]
    [InlineData(95, Sky.Storm)]
    public void Codes_become_skies(int code, Sky sky) => Assert.Equal(sky, WeatherReport.SkyFromCode(code));

    [Fact]
    public async Task Asks_once_and_then_every_twenty_minutes()
    {
        var weather = await Started();
        await After(weather, TimeSpan.FromMinutes(19));
        Assert.Equal(1, _source.Asked);
        await After(weather, TimeSpan.FromMinutes(1));
        Assert.Equal(2, _source.Asked);
    }

    [Fact]
    public async Task Without_internet_keeps_the_last_report_for_a_while_and_retries()
    {
        var weather = await Started();
        _source.Fails = true;
        await After(weather, TimeSpan.FromMinutes(20));
        Assert.NotNull(weather.Report);
        await After(weather, TimeSpan.FromMinutes(2));
        Assert.Equal(3, _source.Asked);
        await After(weather, TimeSpan.FromHours(2));
        Assert.Null(weather.Report);

        _source.Fails = false;
        await After(weather, TimeSpan.FromMinutes(2));
        Assert.NotNull(weather.Report);
    }

    [Fact]
    public async Task Answer_for_the_previous_city_is_ignored()
    {
        var weather = new WeatherService(_time, _source, new NoCity());
        var slow = new TaskCompletionSource();
        _source.Wait = slow.Task;
        weather.Choose(Soria);
        weather.Choose(Lugo);
        _source.Wait = Task.CompletedTask;
        slow.SetResult();
        await weather.Pending;
        Assert.Null(weather.Report);

        await After(weather, TimeSpan.FromSeconds(1));
        Assert.Equal(Lugo, _source.LastCity);
        Assert.NotNull(weather.Report);
    }

    [Fact]
    public async Task Clock_corrected_backwards_does_not_stop_the_weather()
    {
        var weather = await Started();
        await After(weather, TimeSpan.FromDays(-400));
        Assert.Equal(2, _source.Asked);
    }

    [Fact]
    public void Chosen_city_survives_a_restart()
    {
        var folder = Directory.CreateTempSubdirectory("perihelio-").FullName;
        try
        {
            var file = Path.Combine(folder, "ciudad.txt");
            Assert.Null(new FileCityStore(file).Load());
            new FileCityStore(file).Save(Soria);
            Assert.Equal(Soria, new FileCityStore(file).Load());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Un signo cambiado en una coordenada mandaría una ciudad al mar o a otro país.</summary>
    [Fact]
    public void Every_city_is_in_Spain_and_only_once()
    {
        Assert.Equal(52, City.All.Select(city => city.Name).Distinct().Count());
        Assert.Equal(52, City.All.Select(city => (city.Latitude, city.Longitude)).Distinct().Count());
        Assert.All(City.All, city =>
        {
            Assert.InRange(city.Latitude, 28, 43.8);
            Assert.InRange(city.Longitude, -16.3, 3.3);
        });
    }

    private async Task<WeatherService> Started()
    {
        var weather = new WeatherService(_time, _source, new NoCity());
        weather.Choose(Soria);
        await weather.Pending;
        return weather;
    }

    private async Task After(WeatherService weather, TimeSpan wait)
    {
        _time.Now += wait;
        weather.Tick();
        await weather.Pending;
    }

    private sealed class Source(TimeProvider time) : IWeatherSource
    {
        public int Asked { get; private set; }

        public City? LastCity { get; private set; }

        public bool Fails { get; set; }

        public Task Wait { get; set; } = Task.CompletedTask;

        public async Task<WeatherReport> GetAsync(City city, CancellationToken cancel)
        {
            Asked++;
            LastCity = city;
            await Wait;
            return Fails
                ? throw new HttpRequestException("sin internet")
                : new WeatherReport(3, Sky.Snow, true, time.GetUtcNow());
        }
    }
}
