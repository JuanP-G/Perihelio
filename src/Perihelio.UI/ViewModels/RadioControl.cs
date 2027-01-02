using Perihelio.Core.Radio;
using Perihelio.Core.Settings;

namespace Perihelio.UI.ViewModels;

/// <summary>La radio con lo que se recuerda de ella: la última emisora, las favoritas y el temporizador.</summary>
public sealed class RadioControl(IRadio player, SleepTimer sleep, Preferences preferences)
{
    private Station? _paused;

    public IRadio Player => player;

    public SleepTimer Sleep => sleep;

    public bool IsOn => player.State is RadioState.Playing or RadioState.Connecting;

    /// <summary>La que suena, o la última que sonó.</summary>
    public Station? Selected => player.Station ?? Station.Find(preferences.Current.LastStation);

    /// <summary>En el orden en que se marcaron.</summary>
    public IEnumerable<Station> Favorites => preferences.Current.Favorites.Select(Station.Find).OfType<Station>();

    public bool IsFavorite(Station station) => preferences.Current.Favorites.Contains(station.Name);

    public void Tick()
    {
        // Callada un momento no es apagada: el temporizador para dormirse sigue contando.
        if (_paused is null)
        {
            sleep.Tick();
        }
    }

    /// <summary>La calla un momento: el altavoz solo puede usarlo uno.</summary>
    public void Pause()
    {
        if (IsOn)
        {
            _paused = player.Station;
            player.Stop();
        }
    }

    /// <summary>Después de <see cref="Pause"/>, la vuelve a poner o la deja apagada.</summary>
    public void Resume(bool plays)
    {
        var station = _paused;
        _paused = null;
        if (plays && station is not null)
        {
            player.Play(station);
        }
    }

    public void Play(Station station)
    {
        _paused = null;
        preferences.Change(settings => settings with { LastStation = station.Name });
        player.Play(station);
    }

    /// <returns>Si había algo que poner o parar.</returns>
    public bool Toggle()
    {
        if (IsOn)
        {
            player.Stop();
        }
        else if (Selected is { } station)
        {
            Play(station);
        }
        else
        {
            return false;
        }

        return true;
    }

    public void ToggleFavorite()
    {
        if (Selected is { } station)
        {
            preferences.Change(settings => settings with
            {
                Favorites = IsFavorite(station)
                    ? [.. settings.Favorites.Where(name => name != station.Name)]
                    : [.. settings.Favorites, station.Name],
            });
        }
    }
}
