using System.IO.Compression;

namespace Perihelio.Core.Updates;

/// <summary>
/// Las versiones instaladas, cada una en su carpeta, y el archivo «estado», que dice cuál se usa y cuál está a
/// prueba. Lo comparte con dispositivo/arranque.sh, que es quien arranca una u otra y quien vuelve atrás. Una
/// versión nueva nunca pisa la que funciona, así que un apagón en cualquier momento deja esa.
/// </summary>
/// <remarks>Las alarmas y los ajustes no están aquí: se guardan fuera de esta carpeta.</remarks>
public sealed class VersionFolders(string root)
{
    /// <summary>El programa que se arranca dentro de cada versión.</summary>
    public const string Program = "Perihelio";

    private const string Folder = "versiones";

    private string StatePath => Path.Combine(root, "estado");

    private string DownloadPath => Path.Combine(root, "descarga.zip");

    /// <summary>La última que se probó y no arrancó.</summary>
    public string? Discarded => Read().Discarded;

    /// <summary>La instalación a la que pertenece un programa, o null si no lo ha arrancado arranque.sh.</summary>
    /// <param name="programFolder">La carpeta en la que está.</param>
    public static VersionFolders? Find(string programFolder)
    {
        var parent = Directory.GetParent(Path.TrimEndingDirectorySeparator(programFolder));
        return parent is { Name: Folder, Parent: { } root } && File.Exists(Path.Combine(root.FullName, "estado"))
            ? new VersionFolders(root.FullName)
            : null;
    }

    /// <summary>Deja puesta la primera versión, sin prueba.</summary>
    public void Start(string version)
    {
        Directory.CreateDirectory(PathOf(version));
        Write(new Installed(version, null, null));
    }

    /// <summary>Baja una versión y la deja a prueba para el próximo arranque.</summary>
    /// <param name="download">Escribe el paquete, ya comprobado, en la ruta que se le da.</param>
    public async Task InstallAsync(Release release, Func<string, Task> download, Action downloaded, CancellationToken cancel)
    {
        var installed = Read();
        Clean(installed);
        var draft = PathOf(release.Version) + ".nueva";
        try
        {
            await download(DownloadPath);
            downloaded();
            await Task.Run(() => Extract(DownloadPath, draft, cancel), cancel);
            Directory.Move(draft, PathOf(release.Version));
            Write(installed with { OnTrial = release.Version, Discarded = null });
        }
        finally
        {
            // Si se queda algo, lo quita la siguiente instalación.
            Try(() => File.Delete(DownloadPath));
            Try(() => Directory.Delete(draft, recursive: true));
        }
    }

    /// <summary>La versión a prueba funciona: pasa a ser la buena.</summary>
    public void Confirm(string version)
    {
        var installed = Read();
        if (installed.OnTrial == version)
        {
            Write(installed with { Current = version, OnTrial = null });
        }
    }

    private static void Extract(string package, string target, CancellationToken cancel)
    {
        var inside = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
        using var zip = ZipFile.OpenRead(package);
        foreach (var entry in zip.Entries)
        {
            cancel.ThrowIfCancellationRequested();
            var path = Path.GetFullPath(Path.Combine(inside, entry.FullName));
            if (!path.StartsWith(inside, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"{entry.FullName} se sale de su carpeta.");
            }

            if (entry.Name.Length == 0)
            {
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var source = entry.Open();
            using var file = File.Create(path);
            source.CopyTo(file);
            file.Flush(flushToDisk: true);
        }

        var program = Path.Combine(target, Program);
        if (!File.Exists(program))
        {
            throw new InvalidDataException($"El paquete no trae {Program}.");
        }

        // Los paquetes hechos en Windows no dicen qué se puede ejecutar.
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(program, File.GetUnixFileMode(program) | UnixFileMode.UserExecute);
        }
    }

    /// <summary>Quita lo que no es la versión en uso: la anterior y los restos de una instalación a medias.</summary>
    private void Clean(Installed installed)
    {
        foreach (var folder in Directory.EnumerateDirectories(Path.Combine(root, Folder)))
        {
            if (Path.GetFileName(folder) != installed.Current)
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    private static void Try(Action clean)
    {
        try
        {
            clean();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    private string PathOf(string version) => Path.Combine(root, Folder, version);

    private Installed Read()
    {
        var values = File.ReadLines(StatePath)
            .Select(line => line.Split('=', 2))
            .Where(parts => parts.Length == 2)
            .ToDictionary(parts => parts[0], parts => parts[1]);
        var current = Get("actual") ?? throw new InvalidDataException("El estado no dice qué versión se usa.");
        return new Installed(current, Get("prueba"), Get("descartada"));

        string? Get(string name) => AppVersion.TryParse(values.GetValueOrDefault(name), out var version) ? version.ToString() : null;
    }

    /// <summary>Los intentos los cuenta arranque.sh: cada cambio desde aquí empieza de cero.</summary>
    private void Write(Installed installed) => SafeFile.Write(StatePath, stream => stream.Write(System.Text.Encoding.ASCII.GetBytes(
        $"actual={installed.Current}\nprueba={installed.OnTrial}\nintentos=0\ndescartada={installed.Discarded}\n")));

    private sealed record Installed(string Current, string? OnTrial, string? Discarded);
}
