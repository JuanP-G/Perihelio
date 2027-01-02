using System.Net.Sockets;
using System.Text;
using Perihelio.Core.Network;
using Perihelio.Device;

namespace Perihelio.Tests;

public sealed class WifiTests
{
    private const string Scan = "bssid / frequency / signal level / flags / ssid\n"
        + "02:00:00:00:00:01\t2412\t-57\t[WPA2-PSK-CCMP][WPS][ESS]\tCasa de Ana\n"
        + "02:00:00:00:00:02\t2437\t-33\t[WPA2-PSK-CCMP][ESS]\tPe\\xc3\\xb1a \\\"1\\\"\n"
        + "02:00:00:00:00:03\t2437\t-80\t[WPA2-PSK-CCMP][ESS]\tCasa de Ana\n"
        + "02:00:00:00:00:04\t2462\t-75\t[ESS]\tCafe\n"
        + "02:00:00:00:00:05\t2462\t-90\t[WPA2-EAP-CCMP][ESS]\tOficina\n"
        + "02:00:00:00:00:06\t2462\t-40\t[WPA2-PSK-CCMP][ESS]\t\n"
        + "02:00:00:00:00:07\t2462\t-91\t[WPA2-SAE-CCMP][ESS]\tSolo WPA3\n"
        + "02:00:00:00:00:08\t2412\t-20\t[ESS]\tNVRAM WARNING: Err = 0x01\n";

    private readonly ManualTime _time = ManualTime.At(2027, 1, 2, 12, 0);
    private readonly List<string> _orders = [];
    private readonly Lock _lock = new();
    private string _status = "wpa_state=DISCONNECTED\n";
    private string _list = "network id / ssid / bssid / flags\n";

    [Fact]
    public void Networks_are_read_once_each_and_the_strongest_first() => Assert.Equal(
        [
            new WifiNetwork("Peña \"1\"", 3, WifiLock.Password), new("Casa de Ana", 3, WifiLock.Password), new("Cafe", 1, WifiLock.Open),
            new("Oficina", 0, WifiLock.Unsupported), new("Solo WPA3", 0, WifiLock.Unsupported),
        ],
        DeviceWifi.NetworksIn(Scan));

    /// <summary>El ejemplo que trae la norma del wifi.</summary>
    [Fact]
    public void Key_is_the_one_networks_use() =>
        Assert.Equal("f42c6fc52df0ebef9ebb4b90b38a5f902e83fe1b135a70e23aed762e9710a12e", DeviceWifi.KeyFor("IEEE", "password"));

    [Fact]
    public void Connecting_saves_the_network_only_when_it_works()
    {
        using var wifi = Wifi();
        wifi.Connect(new WifiNetwork("Casa", 3, WifiLock.Password), "una clave larga");
        Until(() => wifi.State == WifiState.Connecting);
        Assert.Equal("Casa", wifi.Name);
        Assert.DoesNotContain("SAVE_CONFIG", Orders());
        Assert.Contains("SET_NETWORK 0 ssid 43617361", Orders());
        Assert.DoesNotContain(Orders(), order => order.Contains("una clave larga"));

        // Sigue contestando por la de antes un momento, y eso no es haber conectado.
        Answer("wpa_state=COMPLETED\nssid=Otra\n");
        wifi.Tick();
        Assert.Equal(WifiState.Connecting, wifi.State);
        Answer("bssid=02:00:00:00:00:01\nssid=Casa\nwpa_state=COMPLETED\n");
        wifi.Tick();
        Assert.Equal((WifiState.Connected, "Casa"), (wifi.State, wifi.Name));
        Assert.Single(Orders(), order => order == "SAVE_CONFIG");
    }

    [Theory]
    [InlineData(true, WifiState.WrongPassword)]
    [InlineData(false, WifiState.NoAnswer)]
    public void A_network_that_does_not_work_brings_back_the_one_before(bool isRejected, WifiState expected)
    {
        using var wifi = Wifi();
        wifi.Connect(new WifiNetwork("Casa", 3, WifiLock.Password), "equivocada");
        Until(() => wifi.State == WifiState.Connecting);
        if (isRejected)
        {
            _list += "0\tCasa\tany\t[CURRENT][TEMP-DISABLED]\n";
        }
        else
        {
            _time.Now += DeviceWifi.ConnectLimit + TimeSpan.FromSeconds(1);
        }

        wifi.Tick();
        Assert.Equal((expected, "Casa"), (wifi.State, wifi.Name));
        Assert.Contains("RECONFIGURE", Orders());
        Assert.DoesNotContain("SAVE_CONFIG", Orders());
    }

    [Fact]
    public void Search_shows_what_it_finds_and_ends()
    {
        using var wifi = Wifi();
        wifi.Search();
        Until(() => wifi.Networks.Count == 5);
        Assert.True(wifi.IsSearching);
        _time.Now += DeviceWifi.SearchFor + TimeSpan.FromSeconds(1);
        wifi.Tick();
        Assert.False(wifi.IsSearching);
        Assert.Equal(5, wifi.Networks.Count);
    }

    [Fact]
    public void Without_the_program_it_is_off()
    {
        Assert.Null(new WpaControl("/no/existe", "/tampoco").Ask("STATUS"));
        using var wifi = new DeviceWifi(_ => null, _time, action => action());
        wifi.Tick();
        Assert.Equal(WifiState.Off, wifi.State);
    }

    [Fact]
    public async Task Program_is_asked_through_its_socket()
    {
        // Windows no tiene este tipo de canal.
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var folder = Directory.CreateTempSubdirectory("perihelio-").FullName;
        try
        {
            var path = Path.Combine(folder, "red");
            using var program = new Socket(AddressFamily.Unix, SocketType.Dgram, ProtocolType.Unspecified);
            program.Bind(new UnixDomainSocketEndPoint(path));
            var control = new WpaControl(path, Path.Combine(folder, "yo"));
            for (var times = 0; times < 2; times++)
            {
                var asking = Task.Run(() => control.Ask("PING"));
                var order = new byte[64];
                var from = program.ReceiveFrom(order, out var length);
                Assert.Equal("PING", Encoding.UTF8.GetString(order, 0, length));
                program.SendTo("PONG\n"u8.ToArray(), from);
                Assert.Equal("PONG\n", await asking);
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private DeviceWifi Wifi() => new(Ask, _time, action => action());

    private string Ask(string order)
    {
        lock (_lock)
        {
            _orders.Add(order);
            return order switch { "STATUS" => _status, "SCAN_RESULTS" => Scan, "ADD_NETWORK" => "0\n", "LIST_NETWORKS" => _list, _ => "OK\n" };
        }
    }

    private void Answer(string status)
    {
        lock (_lock)
        {
            _status = status;
        }
    }

    private List<string> Orders()
    {
        lock (_lock)
        {
            return [.. _orders];
        }
    }

    private static void Until(Func<bool> done) => Assert.True(SpinWait.SpinUntil(done, TimeSpan.FromSeconds(10)));
}

file static class SocketExtensions
{
    public static System.Net.EndPoint ReceiveFrom(this Socket socket, byte[] into, out int length)
    {
        System.Net.EndPoint from = new UnixDomainSocketEndPoint("/x");
        length = socket.ReceiveFrom(into, ref from);
        return from;
    }
}
