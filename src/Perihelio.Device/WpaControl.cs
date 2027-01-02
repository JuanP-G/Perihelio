using System.Net.Sockets;
using System.Text;

namespace Perihelio.Device;

/// <summary>
/// Habla con wpa_supplicant, el programa que lleva el wifi, por su propio canal. Así la contraseña no pasa por la línea de
/// órdenes de otro programa, donde se podría leer.
/// </summary>
public sealed class WpaControl(string path, string answersTo)
{
    private const int Patience = 3000;

    /// <summary>Lo que contesta, o null si no está.</summary>
    public string? Ask(string order)
    {
        if (!OperatingSystem.IsLinux() || !File.Exists(path))
        {
            return null;
        }

        try
        {
            File.Delete(answersTo);
            using var socket = new Socket(AddressFamily.Unix, SocketType.Dgram, ProtocolType.Unspecified) { ReceiveTimeout = Patience };
            socket.Bind(new UnixDomainSocketEndPoint(answersTo));
            socket.Connect(new UnixDomainSocketEndPoint(path));
            socket.Send(Encoding.UTF8.GetBytes(order));
            var answer = new byte[32768];
            return Encoding.UTF8.GetString(answer, 0, socket.Receive(answer));
        }
        catch (Exception error) when (error is SocketException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
