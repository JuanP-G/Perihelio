using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Radio;

namespace Perihelio.UI.ViewModels;

/// <summary>El título de un apartado dentro de la lista.</summary>
public sealed record HeadRow(string Text);

/// <summary>Una comunidad autónoma, que se abre al tocarla.</summary>
public sealed record AreaRow(string Name, string Note, IRelayCommand Open);

/// <summary>Arriba de las emisoras de una comunidad: dónde se está y cómo volver a las demás.</summary>
public sealed record AreaTitleRow(string Name, IRelayCommand Leave);

public sealed partial class StationRow(Station station, string note, IRelayCommand play) : ObservableObject
{
    [ObservableProperty]
    private bool _isPlaying;

    public Station Station => station;

    /// <summary>Vacía cuando solo repetiría el título del apartado.</summary>
    public string Note => note;

    public IRelayCommand Play => play;
}
