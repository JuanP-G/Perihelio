using System.Text.Json;

namespace Perihelio.Core.Weather;

/// <summary>El tiempo que hace en la ciudad elegida.</summary>
public interface IWeather
{
    event EventHandler? Changed;

    City? City { get; }

    /// <summary>El tiempo de ahora, o null si no se sabe.</summary>
    WeatherReport? Report { get; }

    void Tick();

    void Choose(City city);
}

/// <summary>
/// Mantiene el tiempo al día. Como las alarmas, no tiene temporizador propio: se llama a <see cref="Tick"/>
/// cada segundo y casi siempre no hace nada.
/// </summary>
public sealed class WeatherService(TimeProvider time, IWeatherSource source, ICityStore store) : IWeather
{
    /// <summary>El servicio publica un dato nuevo cada 15 minutos: pedirlo más a menudo no sirve.</summary>
    public static readonly TimeSpan RefreshEvery = TimeSpan.FromMinutes(20);

    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(2);

    /// <summary>Sin internet se conserva el último dato este rato; después es mejor no enseñar nada.</summary>
    public static readonly TimeSpan KeepFor = TimeSpan.FromHours(2);

    private DateTimeOffset _nextRequest = DateTimeOffset.MinValue;
    private bool _isAsking;

    public event EventHandler? Changed;

    public City? City { get; private set; } = store.Load();

    public WeatherReport? Report { get; private set; }

    /// <summary>La última petición. Solo lo usan las pruebas, para esperarla.</summary>
    public Task Pending { get; private set; } = Task.CompletedTask;

    public void Tick()
    {
        var now = time.GetUtcNow();

        if (Report is { } report && (now - report.ReceivedAt).Duration() > KeepFor)
        {
            Set(null);
        }

        // Si la hora se corrige hacia atrás, la próxima petición quedaría lejísimos: se pide ya.
        if (_nextRequest - now > RefreshEvery)
        {
            _nextRequest = now;
        }

        if (City is { } city && !_isAsking && now >= _nextRequest)
        {
            Pending = AskAsync(city);
        }
    }

    public void Choose(City city)
    {
        City = city;
        store.Save(city);
        _nextRequest = DateTimeOffset.MinValue;
        Set(null);
        Tick();
    }

    private async Task AskAsync(City city)
    {
        _isAsking = true;
        try
        {
            var report = await source.GetAsync(city, CancellationToken.None);

            // Se cambió de ciudad mientras llegaba la respuesta: esta ya no vale.
            if (city == City)
            {
                _nextRequest = time.GetUtcNow() + RefreshEvery;
                Set(report);
            }
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (city == City)
            {
                _nextRequest = time.GetUtcNow() + RetryAfter;
            }
        }
        finally
        {
            _isAsking = false;
        }
    }

    private void Set(WeatherReport? report)
    {
        if (report != Report)
        {
            Report = report;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
