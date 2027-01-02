using System.IO.Compression;

namespace Perihelio.Core.Updates;

/// <summary>
/// Las versiones instaladas, cada una en su paquete, y el archivo «estado», que dice cuál se usa y cuál está a
/// prueba. Lo comparte con dispositivo/arranque.sh, que es quien abre una u otra en la memoria y quien vuelve atrás. Una
/// versión nueva nunca pisa la que funciona, así que un apagón en cualquier momento deja esa.
/// </summary>
/// <remarks>Las alarmas y los ajustes no están aquí: se guardan fuera de esta carpeta.</remarks>
public sealed class VersionFolders(string root)
{
    /// <summary>El programa que se arranca dentro de cada versión.</summary>
    public const string Program = "Perihelio";

    /// <summary>Con esta variable, arranque.sh le dice al programa dónde están.</summary>
    public const string RootVariable = "PERIHELIO_VERSIONES";

    private const string Folder = "versiones";

    private string StatePath => Path.Combine(root, "estado");

    /// <summary>La última que se probó y no arrancó.</summary>
    public string? Discarded => Read().Discarded;

    /// <summary>La instalación de la que sale este programa, o null si no lo ha arrancado arranque.sh.</summary>
    public static VersionFolders? Find(string? root) =>
        !string.IsNullOrEmpty(root) && File.Exists(Path.Combine(root, "estado")) ? new VersionFolders(root) : null;

    /// <summary>Deja puesta la primera versión, sin prueba.</summary>
    public void Start(string version)
    {
        Directory.CreateDirectory(Path.Combine(root, Folder));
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
            await download(draft);
            downloaded();
            await Task.Run(() => Check(draft), cancel);
            File.Move(draft, PathOf(release.Version));
            Write(installed with { OnTrial = release.Version, Discarded = null });
        }
        catch
        {
            // Si se queda algo, lo quita la siguiente instalación.
            Try(() => File.Delete(draft));
            throw;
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

    /// <summary>Que traiga el programa, que nada se salga de su carpeta al abrirlo y que esté de verdad en el disco.</summary>
    private static void Check(string package)
    {
        using var file = new FileStream(package, FileMode.Open, FileAccess.ReadWrite);
        file.Flush(flushToDisk: true);
        using var zip = new ZipArchive(file, ZipArchiveMode.Read);
        if (zip.Entries.FirstOrDefault(entry => entry.FullName.Split('/', '\\').Contains("..") || entry.FullName.StartsWith('/') || entry.FullName.StartsWith('\\')) is { } outside)
        {
            throw new InvalidDataException($"{outside.FullName} se sale de su carpeta.");
        }

        if (zip.GetEntry(Program) is null)
        {
            throw new InvalidDataException($"El paquete no trae {Program}.");
        }
    }

    /// <summary>Quita lo que no es la versión en uso: la anterior y los restos de una instalación a medias.</summary>
    private void Clean(Installed installed)
    {
        foreach (var package in Directory.EnumerateFiles(Path.Combine(root, Folder)))
        {
            if (package != PathOf(installed.Current))
            {
                File.Delete(package);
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

    private string PathOf(string version) => Path.Combine(root, Folder, version + ".zip");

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
