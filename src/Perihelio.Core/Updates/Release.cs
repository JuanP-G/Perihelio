using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Perihelio.Core.Updates;

/// <summary>Una versión publicada.</summary>
/// <param name="Platform">Para qué aparato es, por ejemplo linux-arm64.</param>
/// <param name="News">Lo que trae, en frases cortas.</param>
/// <param name="Size">Lo que ocupa el paquete, en bytes.</param>
/// <param name="Sha256">La huella del paquete, en minúsculas.</param>
public sealed record Release(string Version, string Platform, IReadOnlyList<string> News, long Size, string Sha256)
{
    /// <summary>El nombre sale de la versión, así que no hay que fiarse de otro.</summary>
    [JsonIgnore]
    public string PackageName => $"perihelio-{Version}-{Platform}.zip";
}

public sealed class UpdateException(UpdateProblem problem, string message, Exception? cause = null) : Exception(message, cause)
{
    public UpdateProblem Problem => problem;
}

/// <summary>
/// El archivo que se publica en el repositorio: la firma en la primera línea y, debajo, la versión en JSON.
/// Van juntas para que nunca llegue una firma nueva con un archivo viejo. La firma cubre los bytes tal cual,
/// y dentro van la versión y la huella del paquete: con eso basta para fiarse también del paquete.
/// </summary>
public static class ReleaseFile
{
    public const int MaxBytes = 16 * 1024;

    /// <summary>Más grande que esto no es una versión del reloj.</summary>
    public const long MaxPackageBytes = 200L * 1024 * 1024;

    /// <summary>Va delante de lo que se firma, para que la firma no valga para otra cosa.</summary>
    private static readonly byte[] Purpose = "perihelio-actualizacion-v1\n"u8.ToArray();

    /// <summary>Las claves públicas de quien puede publicar, de Updates/claves.txt.</summary>
    public static IReadOnlyList<string> TrustedKeys { get; } = ReadKeys();

    public static byte[] Write(Release release, ECDsa key)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(release, ReleaseJson.Default.Release);
        var signature = key.SignData([.. Purpose, .. json], HashAlgorithmName.SHA256);
        return [.. Encoding.ASCII.GetBytes(Convert.ToBase64String(signature)), (byte)'\n', .. json];
    }

    /// <exception cref="UpdateException">No está firmado por ninguna de las claves, o no se entiende.</exception>
    public static Release Read(ReadOnlySpan<byte> file, IEnumerable<string> keys)
    {
        var end = file.IndexOf((byte)'\n');
        if (end < 0 || !IsSigned(file[(end + 1)..], file[..end], keys))
        {
            throw new UpdateException(UpdateProblem.NotTrusted, "La firma no vale.");
        }

        try
        {
            var release = JsonSerializer.Deserialize(file[(end + 1)..], ReleaseJson.Default.Release);
            if (release is { Platform: not null, News: not null, Sha256.Length: 64, Size: > 0 and <= MaxPackageBytes }
                && AppVersion.TryParse(release.Version, out _))
            {
                return release;
            }
        }
        catch (JsonException error)
        {
            throw new UpdateException(UpdateProblem.NotTrusted, "El archivo de la versión no se entiende.", error);
        }

        throw new UpdateException(UpdateProblem.NotTrusted, "Al archivo de la versión le faltan datos.");
    }

    private static bool IsSigned(ReadOnlySpan<byte> json, ReadOnlySpan<byte> signatureText, IEnumerable<string> keys)
    {
        try
        {
            var signature = Convert.FromBase64String(Encoding.ASCII.GetString(signatureText));
            byte[] signed = [.. Purpose, .. json];
            foreach (var text in keys)
            {
                using var key = ECDsa.Create();
                key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(text), out _);
                if (key.VerifyData(signed, signature, HashAlgorithmName.SHA256))
                {
                    return true;
                }
            }
        }
        catch (Exception error) when (error is FormatException or CryptographicException)
        {
            // Una firma o una clave que no se pueden leer no valen, y ya está.
        }

        return false;
    }

    private static string[] ReadKeys()
    {
        using var reader = new StreamReader(typeof(ReleaseFile).Assembly.GetManifestResourceStream("claves.txt")!);
        return ParseKeys(reader.ReadToEnd());
    }

    /// <summary>Una clave por línea; las que empiezan por # son comentarios.</summary>
    public static string[] ParseKeys(string text) =>
        [.. text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Where(line => line[0] != '#')];
}

[JsonSourceGenerationOptions(
    WriteIndented = true, NewLine = "\n", PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(Release))]
internal sealed partial class ReleaseJson : JsonSerializerContext;
