using CommunityToolkit.Mvvm.Input;

namespace Perihelio.UI.ViewModels;

/// <summary>Una página de la que se puede volver, con el botón o deslizando.</summary>
public interface IPage
{
    IRelayCommand BackCommand { get; }
}
