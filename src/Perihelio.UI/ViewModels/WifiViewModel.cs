using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perihelio.Core.Network;
using Perihelio.UI.Controls;

namespace Perihelio.UI.ViewModels;

public sealed partial class WifiViewModel : ObservableObject, IPage
{
    private readonly IWifi _wifi;
    private readonly Action<WifiNetwork> _askPassword;
    private readonly Action _back;

    [ObservableProperty]
    private IReadOnlyList<WifiRow> _rows = [];

    public WifiViewModel(IWifi wifi, Action<WifiNetwork> askPassword, Action back)
    {
        (_wifi, _askPassword, _back) = (wifi, askPassword, back);
        Update();
        if (wifi.State != WifiState.Connecting)
        {
            wifi.Search();
        }
    }

    public bool CanForget => _wifi.State == WifiState.Connected;

    public bool CanSearch => _wifi.State is not (WifiState.Off or WifiState.Connecting) && !_wifi.IsSearching;

    public string SearchText => _wifi.IsSearching ? "Buscando…" : "Buscar";

    /// <summary>Lo que se enseña cuando no hay lista.</summary>
    public string Empty => Rows.Count > 0 ? ""
        : _wifi.State == WifiState.Off ? "El wifi se está encendiendo. Tarda cerca de un minuto."
        : _wifi.IsSearching ? "Buscando redes…"
        : "No se ve ninguna red. Este reloj solo ve las de 2,4 GHz.";

    /// <summary>Cómo va la conexión, en pocas palabras.</summary>
    public static string Describe(IWifi wifi) => wifi.State switch
    {
        WifiState.Connected => wifi.Name ?? "Conectado",
        WifiState.Connecting => "Conectando…",
        WifiState.WrongPassword => "Contraseña incorrecta",
        WifiState.NoAnswer => "No ha contestado",
        WifiState.Off => "Apagado",
        _ => "Sin conexión",
    };

    public void Update()
    {
        // La que se está usando sale siempre, y la primera.
        var networks = _wifi.Networks.OrderByDescending(network => network.Name == _wifi.Name).ToList();
        if (_wifi.Name is { } name && networks.All(network => network.Name != name))
        {
            networks.Insert(0, new WifiNetwork(name, 3, WifiLock.Password));
        }

        Rows = [.. networks.Select(network => new WifiRow(
            network.Name, Note(network), network.Name == _wifi.Name && _wifi.State == WifiState.Connected,
            new RelayCommand(() => Choose(network), () => network.Lock != WifiLock.Unsupported)))];
        OnPropertyChanged(string.Empty);
    }

    private string Note(WifiNetwork network)
    {
        if (network.Name == _wifi.Name)
        {
            return _wifi.State == WifiState.Connected ? "Conectado" : Describe(_wifi);
        }

        return network.Lock switch
        {
            WifiLock.Unsupported => "No es compatible",
            WifiLock.Open => "Sin contraseña",
            _ => network.Strength switch { 3 => "Llega muy bien", 2 => "Llega bien", 1 => "Llega justa", _ => "Casi no llega" },
        };
    }

    private void Choose(WifiNetwork network)
    {
        if (network.Name == _wifi.Name && _wifi.State is WifiState.Connected or WifiState.Connecting)
        {
            return;
        }

        if (network.Lock == WifiLock.Open)
        {
            _wifi.Connect(network, "");
        }
        else
        {
            _askPassword(network);
        }
    }

    [RelayCommand]
    private void Search() => _wifi.Search();

    [RelayCommand]
    private void Forget() => _wifi.Forget();

    [RelayCommand]
    private void Back() => _back();
}

public sealed record WifiRow(string Name, string Note, bool IsConnected, IRelayCommand Choose);

/// <summary>Se ve lo que se escribe: en una pantalla de cuatro dedos, a ciegas se falla siempre.</summary>
public sealed partial class WifiPasswordViewModel(IWifi wifi, WifiNetwork network, Action back) : ObservableObject, IPage
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    private string _text = "";

    public string Prompt => $"Contraseña de {network.Name}";

    public string Hint => Text.Length is > 0 and < WifiNetwork.ShortestPassword
        ? $"Faltan {WifiNetwork.ShortestPassword - Text.Length} para el mínimo"
        : "";

    private bool CanConnect => Text.Length >= WifiNetwork.ShortestPassword;

    [RelayCommand]
    private void Press(string key) => Text = key switch
    {
        TouchKeyboard.Erase => Text.Length > 0 ? Text[..^1] : "",
        _ when Text.Length < WifiNetwork.LongestPassword => Text + key,
        _ => Text,
    };

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private void Connect()
    {
        wifi.Connect(network, Text);
        back();
    }

    [RelayCommand]
    private void Back() => back();
}
