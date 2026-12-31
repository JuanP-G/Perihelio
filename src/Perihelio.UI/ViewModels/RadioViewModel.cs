using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Radio;

namespace Perihelio.UI.ViewModels;

/// <summary>
/// La radio: a un lado lo que suena y al otro la lista, por apartados. Las locales van por comunidad, que
/// todas seguidas serían ochocientas.
/// </summary>
public sealed partial class RadioViewModel : ObservableObject, IPage
{
    private const int LongName = 15;

    private readonly TimeProvider _time;
    private readonly RadioControl _radio;
    private readonly Action _back;
    private readonly Action _search;
    private readonly StationGroup _favorites;
    private readonly StationGroup _areas;
    private bool _cameFromAreas;
    private (string, string, bool, bool, string) _seen;

    /// <summary>Lo que hay en la lista: títulos, comunidades y emisoras.</summary>
    [ObservableProperty]
    private IReadOnlyList<object> _rows = [];

    /// <summary>En el sitio de la lista se elige cuándo se apaga sola.</summary>
    [ObservableProperty]
    private bool _isChoosingSleep;

    [ObservableProperty]
    private IReadOnlyList<SleepChoice> _sleepChoices = [];

    public RadioViewModel(TimeProvider time, RadioControl radio, Action back, Action search)
    {
        _time = time;
        _radio = radio;
        _back = back;
        _search = search;
        _favorites = new("Favoritas", () => [.. radio.Favorites.Select(station => Row(station, station.Detail))]);
        _areas = new("Por zonas", Areas);
        var music = new StationGroup("Música", () => BySection(StationKind.Music));
        var talk = new StationGroup("Hablada", () => BySection(StationKind.Talk));
        Groups = [_favorites, music, talk, _areas];

        // Se abre donde está la emisora puesta; si no hay, en las favoritas.
        var current = radio.Selected;
        if (radio.Favorites.Any() && (current is null || radio.IsFavorite(current)))
        {
            Show(_favorites);
        }
        else if (current?.Kind == StationKind.Area)
        {
            ShowArea(current.Section);
        }
        else
        {
            Show(current?.Kind == StationKind.Talk ? talk : music);
        }
    }

    public IReadOnlyList<StationGroup> Groups { get; }

    public string Name => _radio.Selected?.Name ?? "Elige una emisora";

    /// <summary>Los nombres largos, más pequeños para que quepan.</summary>
    public bool IsLongName => Name.Length > LongName;

    public string About => _radio.Selected?.Detail ?? "Toca una de la lista";

    public string State => _radio.Player.State switch
    {
        RadioState.Connecting => "Conectando…",
        RadioState.Playing => "En directo",
        RadioState.Failed => _radio.Player.Problem,
        _ => _radio.Selected is null ? "" : "Apagada",
    };

    public bool HasStation => _radio.Selected is not null;

    public bool IsOn
    {
        get => _radio.IsOn;
        set
        {
            if (value != _radio.IsOn)
            {
                _radio.Toggle();
            }
        }
    }

    public string Switch => _radio.IsOn ? "Apagar" : "Encender";

    public bool IsFavorite => _radio.Selected is { } station && _radio.IsFavorite(station);

    public bool IsSleepOn => _radio.Sleep.EndsAt is not null;

    public string Sleep => _radio.Sleep.EndsAt is { } end ? $"Se apaga a las {end:H:mm}" : "Apagar más tarde";

    public bool HasNoFavorites => _favorites.IsShown && Rows.Count == 0;

    public void Update()
    {
        // Solo avisa de lo que ha cambiado: se llama cada segundo.
        var seen = (Name, State, IsOn, IsFavorite, Sleep);
        if (seen == _seen)
        {
            return;
        }

        _seen = seen;
        OnPropertyChanged(string.Empty);
        foreach (var row in Rows.OfType<StationRow>())
        {
            row.IsPlaying = IsPlaying(row.Station);
        }
    }

    /// <summary>La pestaña elegida.</summary>
    public int ShownGroup => Groups.TakeWhile(group => !group.IsShown).Count();

    /// <summary>Dónde está lo que se ve, de izquierda a derecha: una comunidad queda a la derecha de la lista de todas.</summary>
    public double Place { get; private set; }

    [RelayCommand]
    private void Show(StationGroup chosen) => Show(chosen, chosen.Rows(), isInside: false);

    private void Show(StationGroup chosen, IReadOnlyList<object> rows, bool isInside)
    {
        IsChoosingSleep = false;
        _cameFromAreas = false;
        foreach (var group in Groups)
        {
            group.IsShown = group == chosen;
        }

        Place = ShownGroup + (isInside ? 0.5 : 0);
        Rows = rows;
        OnPropertyChanged(nameof(ShownGroup));
        OnPropertyChanged(nameof(HasNoFavorites));
    }

    private void ShowArea(string area) => Show(
        _areas,
        [
            new AreaTitleRow(area, new RelayCommand(() => Show(_areas))),
            .. In(StationKind.Area).Where(station => station.Section == area).Select(station => Row(station, station.About)),
        ],
        isInside: true);

    private List<object> Areas() => [.. In(StationKind.Area).CountBy(station => station.Section).Select(area =>
        new AreaRow(area.Key, $"{area.Value} emisoras", new RelayCommand(() =>
        {
            ShowArea(area.Key);
            _cameFromAreas = true;
        })))];

    private List<object> BySection(StationKind kind)
    {
        var rows = new List<object>();
        var section = "";
        foreach (var station in In(kind))
        {
            if (station.Section != section)
            {
                section = station.Section;
                rows.Add(new HeadRow(section));
            }

            rows.Add(Row(station, station.About == section ? "" : station.About));
        }

        return rows;
    }

    private static IEnumerable<Station> In(StationKind kind) => Station.All.Where(station => station.Kind == kind);

    private StationRow Row(Station station, string note) =>
        new(station, note, new RelayCommand(() => _radio.Play(station))) { IsPlaying = IsPlaying(station) };

    private bool IsPlaying(Station station) => _radio.IsOn && station == _radio.Selected;

    [RelayCommand]
    private void ToggleFavorite()
    {
        _radio.ToggleFavorite();
        Update();
        if (_favorites.IsShown && !IsChoosingSleep)
        {
            Show(_favorites);
        }
    }

    [RelayCommand]
    private void ChooseSleep()
    {
        var now = _time.GetLocalNow();
        SleepChoices = [.. SleepTimer.Choices.Select(minutes => new SleepChoice(
            Length(minutes), $"a las {now.AddMinutes(minutes):H:mm}", new RelayCommand(() => SleepIn(minutes))))];
        IsChoosingSleep = !IsChoosingSleep;
    }

    private static string Length(int minutes) => minutes switch
    {
        60 => "1 hora",
        _ when minutes % 60 == 0 => $"{minutes / 60} horas",
        _ => $"{minutes} min",
    };

    /// <summary>Con la radio apagada también vale: la enciende.</summary>
    private void SleepIn(int minutes)
    {
        IsOn = true;
        _radio.Sleep.Set(minutes);
        IsChoosingSleep = false;
        Update();
    }

    [RelayCommand]
    private void CancelSleep()
    {
        _radio.Sleep.Set(0);
        IsChoosingSleep = false;
        Update();
    }

    [RelayCommand]
    private void Search() => _search();

    [RelayCommand]
    private void Back()
    {
        if (IsChoosingSleep)
        {
            IsChoosingSleep = false;
        }
        else if (_cameFromAreas)
        {
            Show(_areas);
        }
        else
        {
            _back();
        }
    }
}

/// <summary>Una de las pestañas de encima de la lista.</summary>
public sealed partial class StationGroup(string name, Func<IReadOnlyList<object>> rows) : ObservableObject
{
    [ObservableProperty]
    private bool _isShown;

    public string Name => name;

    public IReadOnlyList<object> Rows() => rows();
}

public sealed record SleepChoice(string Text, string At, IRelayCommand Choose);
