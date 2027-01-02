namespace Perihelio.Device;

/// <summary>
/// Los archivos con los que Linux enseña el aparato: la pantalla, el brillo, el sensor y los botones.
/// </summary>
/// <param name="root">La raíz del sistema. En las pruebas, una carpeta con los mismos archivos.</param>
public sealed class DeviceFiles(string root)
{
    public string Screen => Path.Combine(root, "dev", "fb0");

    public string Console => Path.Combine(root, "dev", "tty0");

    public string Inputs => Path.Combine(root, "dev", "input");

    /// <summary>Por donde wpa_supplicant atiende a la tarjeta de red, y por donde le contesta a Perihelio.</summary>
    public string WifiControl => Path.Combine(root, "run", "wpa_supplicant", "red");

    public string WifiAnswers => Path.Combine(root, "run", "perihelio-wifi");

    /// <summary>Alarmas, ciudad y ajustes. Fuera de la carpeta del programa, que se cambia al actualizar.</summary>
    public string Data => Path.Combine(root, "var", "lib", "perihelio");

    /// <summary>Lo que dice un archivo de /sys, o null si no existe o el aparato no responde.</summary>
    public string? Read(params string[] path) => ReadFile(Path.Combine([root, "sys", .. path]));

    /// <summary>La carpeta del primer aparato de un tipo que tiene un archivo, o null si no hay ninguno.</summary>
    public string? Find(string kind, string file)
    {
        try
        {
            return Directory.EnumerateDirectories(Path.Combine(root, "sys", kind))
                .Order(StringComparer.Ordinal)
                .FirstOrDefault(folder => File.Exists(Path.Combine(folder, file)));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Una carpeta de /sys, o null si no tiene ese archivo.</summary>
    public string? Folder(string path, string file) =>
        Path.Combine(root, "sys", path) is var folder && File.Exists(Path.Combine(folder, file)) ? folder : null;

    public static string? ReadFile(string path)
    {
        try
        {
            return File.ReadAllText(path).Trim();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Escribir en un archivo que no existe lo crearía, y en /sys eso no se puede.</summary>
    public static void WriteIfExists(string path, string value)
    {
        if (File.Exists(path))
        {
            Write(path, value);
        }
    }

    public static bool Write(string path, string value)
    {
        try
        {
            File.WriteAllText(path, value);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
