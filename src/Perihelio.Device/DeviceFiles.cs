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
