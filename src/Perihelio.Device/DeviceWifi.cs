using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Perihelio.Core.Network;

namespace Perihelio.Device;

/// <summary>El wifi del reloj. Lo enciende wifi.sh y lo lleva wpa_supplicant; aquí solo se le pregunta y se le manda.</summary>
/// <param name="ask">Le da una orden a wpa_supplicant y devuelve lo que contesta, o null si no está.</param>
/// <param name="post">Lleva un aviso al hilo de la interfaz.</param>
public sealed partial class DeviceWifi(Func<string, string?> ask, TimeProvider time, Action<Action> post) : IWifi, IDisposable
{
    public static readonly TimeSpan SearchFor = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan ConnectLimit = TimeSpan.FromSeconds(30);

    /// <summary>Cada cuántos segundos se mira si no hay nada en marcha.</summary>
    private const int RestEvery = 5;

    /// <summary>El controlador de MediaTek avisa con una red inventada de que no tiene los datos de fábrica.</summary>
    private const string ChipWarning = "NVRAM WARNING";

    private readonly Lock _lock = new();
    private Timer? _timer;
    private int _ticks;
    private long? _searchedAt;
    private (string Name, long At)? _connecting;
    private (WifiState State, string Name)? _problem;
    private Seen _seen = new(WifiState.Off, null, [], false);

    public event EventHandler? Changed;

    public WifiState State { get; private set; }

    public string? Name { get; private set; }

    public IReadOnlyList<WifiNetwork> Networks { get; private set; } = [];

    public bool IsSearching { get; private set; }

    public void Start() => _timer = new Timer(_ => Tick(), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));

    public void Dispose() => _timer?.Dispose();

    public void Search() => Later(() =>
    {
        ask("SCAN");
        _searchedAt = time.GetTimestamp();
    });

    public void Connect(WifiNetwork network, string password) => Later(() =>
    {
        // Solo se guarda cuando conecta: hasta entonces la anterior sigue en su archivo.
        ask("REMOVE_NETWORK all");
        var id = ask("ADD_NETWORK")?.Trim();
        ask($"SET_NETWORK {id} ssid {Convert.ToHexStringLower(Encoding.UTF8.GetBytes(network.Name))}");
        ask(network.Lock == WifiLock.Open
            ? $"SET_NETWORK {id} key_mgmt NONE"
            : $"SET_NETWORK {id} psk {KeyFor(network.Name, password)}");
        ask($"SELECT_NETWORK {id}");
        (_connecting, _problem) = ((network.Name, time.GetTimestamp()), null);
    });

    public void Forget() => Later(() =>
    {
        ask("REMOVE_NETWORK all");
        ask("SAVE_CONFIG");
        (_connecting, _problem) = (null, null);
    });

    /// <summary>La clave que de verdad usa la red. Es lo que se guarda, y no la contraseña tal como se escribió.</summary>
    public static string KeyFor(string network, string password) => Convert.ToHexStringLower(
        Rfc2898DeriveBytes.Pbkdf2(password, Encoding.UTF8.GetBytes(network), 4096, HashAlgorithmName.SHA1, 32));

    /// <summary>Las redes de la respuesta a SCAN_RESULTS. De las repetidas, la que mejor llega.</summary>
    public static IReadOnlyList<WifiNetwork> NetworksIn(string? answer) =>
    [
        .. (answer ?? "").Split('\n').Skip(1)
            .Select(line => line.Split('\t'))
            .Where(fields => fields.Length >= 5)
            .Select(fields => (Network: new WifiNetwork(Decode(fields[4]), 0, LockIn(fields[3])), Signal: Number(fields[2])))
            // Las ocultas vienen sin nombre o con él lleno de ceros.
            .Where(seen => seen.Network.Name.Trim('\0', ' ').Length > 0 && !seen.Network.Name.StartsWith(ChipWarning, StringComparison.Ordinal))
            .GroupBy(seen => seen.Network.Name)
            .Select(same => same.MaxBy(seen => seen.Signal))
            .OrderByDescending(seen => seen.Signal)
            .Select(seen => seen.Network with { Strength = StrengthOf(seen.Signal) }),
    ];

    public void Tick()
    {
        // Si la vez anterior aún no ha terminado, esta sobra.
        if (_lock.TryEnter())
        {
            try
            {
                if (_connecting is not null || _searchedAt is not null || _ticks++ % RestEvery == 0)
                {
                    Look();
                }
            }
            finally
            {
                _lock.Exit();
            }
        }
    }

    private void Later(Action work) => ThreadPool.QueueUserWorkItem(_ =>
    {
        lock (_lock)
        {
            work();
            Look();
        }
    });

    private void Look()
    {
        var status = ask("STATUS")?.Split('\n').Select(line => line.Split('=', 2)).Where(pair => pair.Length == 2)
            .DistinctBy(pair => pair[0]).ToDictionary(pair => pair[0], pair => pair[1]);
        var name = status?.GetValueOrDefault("ssid") is { } ssid ? Decode(ssid) : null;
        var isConnected = status?.GetValueOrDefault("wpa_state") == "COMPLETED";

        if (_connecting is { } wanted && status is not null)
        {
            if (isConnected && name == wanted.Name)
            {
                ask("SAVE_CONFIG");
                _connecting = null;
            }
            else if (ask("LIST_NETWORKS")?.Contains("[TEMP-DISABLED]") == true)
            {
                GiveUp(WifiState.WrongPassword);
            }
            else if (time.GetElapsedTime(wanted.At) > ConnectLimit)
            {
                GiveUp(WifiState.NoAnswer);
            }
        }

        var networks = _seen.Networks;
        if (_searchedAt is { } since)
        {
            networks = NetworksIn(ask("SCAN_RESULTS"));
            _searchedAt = time.GetElapsedTime(since) < SearchFor ? since : null;
        }

        var (state, about) = status is null ? (WifiState.Off, null)
            : _connecting is { } trying ? (WifiState.Connecting, trying.Name)
            : _problem is { } problem ? (problem.State, problem.Name)
            : isConnected ? (WifiState.Connected, name)
            : (WifiState.Disconnected, (string?)null);
        Tell(new Seen(state, about, networks, _searchedAt is not null));

        void GiveUp(WifiState why)
        {
            (_problem, _connecting) = ((why, wanted.Name), null);
            // Vuelve a leer lo guardado, que es la red de antes.
            ask("RECONFIGURE");
        }
    }

    private void Tell(Seen now)
    {
        if (now.State == _seen.State && now.Name == _seen.Name && now.IsSearching == _seen.IsSearching
            && now.Networks.SequenceEqual(_seen.Networks))
        {
            return;
        }

        if (now.State != _seen.State)
        {
            // Sin el nombre de la red: el registro lo lee más gente.
            Console.WriteLine($"Wifi: {now.State}");
        }

        _seen = now;
        post(() =>
        {
            (State, Name, Networks, IsSearching) = (now.State, now.Name, now.Networks, now.IsSearching);
            Changed?.Invoke(this, EventArgs.Empty);
        });
    }

    private static WifiLock LockIn(string flags) =>
        flags.Contains("-PSK", StringComparison.Ordinal) ? WifiLock.Password
        : flags.Contains("WPA", StringComparison.Ordinal) || flags.Contains("WEP", StringComparison.Ordinal)
            || flags.Contains("RSN", StringComparison.Ordinal) || flags.Contains("OWE", StringComparison.Ordinal) ? WifiLock.Unsupported
        : WifiLock.Open;

    private static int StrengthOf(int signal) => signal switch
    {
        >= -60 => 3,
        >= -70 => 2,
        >= -80 => 1,
        _ => 0,
    };

    private static int Number(string text) => int.TryParse(text, CultureInfo.InvariantCulture, out var number) ? number : -100;

    /// <summary>Las letras que no son inglesas vienen como \xc3\xb1, y las comillas y las barras, con una barra delante.</summary>
    private static string Decode(string name)
    {
        var bytes = Escaped().Replace(name, match => match.Value[1] == 'x'
            ? ((char)Convert.ToByte(match.Value[2..], 16)).ToString()
            : match.Value[1..]);
        return Encoding.UTF8.GetString(Encoding.Latin1.GetBytes(bytes));
    }

    [GeneratedRegex(@"\\(x[0-9a-f]{2}|.)")]
    private static partial Regex Escaped();

    private sealed record Seen(WifiState State, string? Name, IReadOnlyList<WifiNetwork> Networks, bool IsSearching);
}
