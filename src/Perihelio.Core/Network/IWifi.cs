namespace Perihelio.Core.Network;

public enum WifiState
{
    /// <summary>El wifi no ha encendido, o aún no.</summary>
    Off,
    Disconnected,
    Connecting,
    Connected,
    WrongPassword,
    NoAnswer,
}

public enum WifiLock
{
    Open,
    Password,

    /// <summary>Pide algo que este reloj no sabe hacer, como usuario y contraseña de empresa o solo WPA3.</summary>
    Unsupported,
}

/// <param name="Strength">De 0, casi no llega, a 3.</param>
public sealed record WifiNetwork(string Name, int Strength, WifiLock Lock)
{
    public const int ShortestPassword = 8;
    public const int LongestPassword = 63;
}

public interface IWifi
{
    event EventHandler? Changed;

    WifiState State { get; }

    /// <summary>La red de la que habla <see cref="State"/>, o null.</summary>
    string? Name { get; }

    /// <summary>Las que se ven, la más fuerte primero.</summary>
    IReadOnlyList<WifiNetwork> Networks { get; }

    bool IsSearching { get; }

    void Search();

    /// <summary>Si sale bien se recuerda; si no, se vuelve a la que había.</summary>
    void Connect(WifiNetwork network, string password);

    void Forget();
}
