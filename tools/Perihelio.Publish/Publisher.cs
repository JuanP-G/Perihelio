using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Perihelio.Core;
using Perihelio.Core.Updates;

namespace Perihelio.Publish;

/// <summary>Algo que tiene que arreglar quien publica. El mensaje se enseña tal cual.</summary>
public sealed class PublishException(string message) : Exception(message);

/// <summary>Crea la clave, prepara una versión firmada y la revisa. No sube nada a ningún sitio.</summary>
/// <param name="repository">La carpeta del proyecto.</param>
/// <param name="keyFolder">Dónde se guarda la clave privada, siempre fuera del proyecto.</param>
public sealed class Publisher(string repository, string keyFolder)
{
    public const int MinimumPassword = 12;

    /// <summary>Más largo no se lee de un vistazo en la pantalla del reloj.</summary>
    public const int MaxNews = 8;
    public const int MaxNewsLength = 70;

    private static readonly PbeParameters Encryption = new(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000);

    public string KeyPath => Path.Combine(keyFolder, "clave-privada.pem");

    private string TrustedPath => Path.Combine(repository, "src", "Perihelio.Core", "Updates", "claves.txt");

    private string FilePath => Path.Combine(repository, ReleaseFeed.FilePath);

    /// <summary>Crea la clave, la guarda cifrada y apunta la pública en el proyecto.</summary>
    public void CreateKey(string password)
    {
        if (File.Exists(KeyPath))
        {
            throw new PublishException($"Ya hay una clave en {KeyPath}. No se sustituye: los relojes instalados solo se fían de ella.");
        }

        if (password.Length < MinimumPassword)
        {
            throw new PublishException($"La contraseña tiene que tener al menos {MinimumPassword} caracteres.");
        }

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Directory.CreateDirectory(keyFolder);
        File.WriteAllText(KeyPath, key.ExportEncryptedPkcs8PrivateKeyPem(password, Encryption));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(KeyPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.AppendAllText(TrustedPath, Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()) + "\n");
    }

    /// <summary>Empaqueta un programa ya compilado y escribe el archivo firmado que leen los relojes.</summary>
    /// <param name="program">La carpeta que deja «dotnet publish».</param>
    /// <returns>El paquete, que hay que subir a la release.</returns>
    public string Prepare(string program, string platform, string password)
    {
        var version = CheckProgram(program);
        var news = CheckNews(version);
        using var key = OpenKey(password);
        CheckProgramTrusts(program, key);

        var output = Directory.CreateDirectory(Path.Combine(repository, "paquetes")).FullName;
        var package = Path.Combine(output, new Release(version, platform, news, 1, "").PackageName);
        File.Delete(package);
        ZipFile.CreateFromDirectory(program, package, CompressionLevel.SmallestSize, includeBaseDirectory: false);

        using var content = File.OpenRead(package);
        if (content.Length > ReleaseFile.MaxPackageBytes)
        {
            throw new PublishException("El paquete ocupa demasiado: los relojes no lo aceptarían.");
        }

        var release = new Release(version, platform, news, content.Length, Convert.ToHexStringLower(SHA256.HashData(content)));
        var file = ReleaseFile.Write(release, key);
        ReleaseFile.Read(file, ReleaseFile.ParseKeys(File.ReadAllText(TrustedPath)));
        SafeFile.Write(FilePath, stream => stream.Write(file));
        return package;
    }

    /// <summary>
    /// La versión que lleva dentro tiene que ser la que se anuncia. Si no, el reloj la instalaría, seguiría creyendo
    /// que tiene la anterior y la volvería a instalar cada noche.
    /// </summary>
    private string CheckProgram(string program)
    {
        if (!File.Exists(Path.Combine(program, VersionFolders.Program)))
        {
            throw new PublishException($"En {program} no hay un programa llamado {VersionFolders.Program}.");
        }

        var core = Path.Combine(program, "Perihelio.Core.dll");
        var built = File.Exists(core) ? FileVersionInfo.GetVersionInfo(core).ProductVersion?.Split('+')[0] : null;
        if (!AppVersion.TryParse(built, out var version))
        {
            throw new PublishException($"No se puede leer la versión de {core}.");
        }

        if (File.Exists(FilePath))
        {
            var last = ReleaseFile.Read(File.ReadAllBytes(FilePath), ReleaseFile.ParseKeys(File.ReadAllText(TrustedPath)));
            if (AppVersion.TryParse(last.Version, out var published) && version <= published)
            {
                throw new PublishException($"La {built} no es más nueva que la {last.Version}, que ya está preparada. Sube la versión en Directory.Build.props.");
            }
        }

        return built!;
    }

    /// <summary>Compilado antes de crear la clave no la lleva dentro, y el reloj que lo instale no se actualizaría más.</summary>
    private static void CheckProgramTrusts(string program, ECDsa key)
    {
        var known = Encoding.ASCII.GetBytes(Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
        if (File.ReadAllBytes(Path.Combine(program, "Perihelio.Core.dll")).AsSpan().IndexOf(known) < 0)
        {
            throw new PublishException("El programa se compiló sin esta clave. Vuelve a compilarlo, que ya está en claves.txt.");
        }
    }

    private IReadOnlyList<string> CheckNews(string version)
    {
        var (_, news) = ReleaseNotes.Parse(File.ReadAllText(Path.Combine(repository, "NOVEDADES.md")))
            .FirstOrDefault(entry => entry.Version == version);
        if (news is not { Count: > 0 and <= MaxNews })
        {
            throw new PublishException($"NOVEDADES.md tiene que contar qué trae la {version}: entre 1 y {MaxNews} líneas.");
        }

        return news.FirstOrDefault(line => line.Length > MaxNewsLength) is { } tooLong
            ? throw new PublishException($"Esta novedad pasa de {MaxNewsLength} letras: {tooLong}")
            : news;
    }

    private ECDsa OpenKey(string password)
    {
        if (!File.Exists(KeyPath))
        {
            throw new PublishException($"No hay clave en {KeyPath}. Créala con la orden «clave».");
        }

        var key = ECDsa.Create();
        try
        {
            key.ImportFromEncryptedPem(File.ReadAllText(KeyPath), password);
            return key;
        }
        catch (CryptographicException)
        {
            key.Dispose();
            throw new PublishException("La contraseña no es esa.");
        }
    }
}
