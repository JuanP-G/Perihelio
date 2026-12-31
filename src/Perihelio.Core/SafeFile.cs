namespace Perihelio.Core;

/// <summary>
/// Escritura que aguanta un apagón. El reloj no tiene batería y puede apagarse a la mitad, así que se escribe
/// en un archivo aparte y se cambia por el bueno al final.
/// </summary>
public static class SafeFile
{
    public static void Write(string path, Action<Stream> write)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".nuevo";
        using (var stream = File.Create(temporary))
        {
            write(stream);
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporary, path, overwrite: true);
    }
}
