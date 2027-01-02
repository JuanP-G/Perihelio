using System.Net;
using System.Security.Cryptography;

namespace Perihelio.Core.Updates;

/// <summary>
/// Las versiones que se publican en GitHub: el archivo firmado de la rama main dice cuál es la última, y el
/// paquete está en su release. No usa la API de GitHub, que limita las consultas, ni manda dato alguno.
/// </summary>
public sealed class ReleaseFeed(HttpClient http, string repository, string platform, IReadOnlyList<string> keys)
{
    public const string FilePath = "actualizacion/version.txt";

    /// <summary>Cuánto se espera a que llegue algo más antes de darlo por cortado.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(30);

    public bool IsConfigured => repository.Length > 0 && keys.Count > 0;

    public static HttpClient CreateClient() => new() { Timeout = Silence };

    /// <param name="repository">«usuario/nombre» en GitHub, o la dirección de otro servidor que tenga los dos archivos juntos.</param>
    public static Uri FileAddress(string repository) => new(IsServer(repository)
        ? $"{repository}/version.txt" : $"https://raw.githubusercontent.com/{repository}/main/{FilePath}");

    public static Uri PackageAddress(string repository, Release release) =>
        new(IsServer(repository)
            ? $"{repository}/{release.PackageName}"
            : $"https://github.com/{repository}/releases/download/v{release.Version}/{release.PackageName}");

    /// <exception cref="UpdateException">No se ha podido leer, o no es de fiar.</exception>
    public async Task<Release> GetLatestAsync(CancellationToken cancel)
    {
        using var file = new MemoryStream();
        await FetchAsync(FileAddress(repository), file, ReleaseFile.MaxBytes, null, cancel).ConfigureAwait(false);
        var release = ReleaseFile.Read(file.ToArray(), keys);
        return release.Platform == platform
            ? release
            : throw new UpdateException(UpdateProblem.NotTrusted, $"Es para {release.Platform}, no para {platform}.");
    }

    /// <summary>Baja el paquete y comprueba que es el que se firmó.</summary>
    /// <exception cref="UpdateException">No ha llegado entero o no es el que se firmó.</exception>
    public async Task DownloadAsync(Release release, string path, IProgress<double>? progress, CancellationToken cancel)
    {
        var file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite);
        await using (file.ConfigureAwait(false))
        {
            await FetchAsync(PackageAddress(repository, release), file, release.Size, progress, cancel).ConfigureAwait(false);
            file.Position = 0;
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancel).ConfigureAwait(false));
            if (file.Length != release.Size || hash != release.Sha256)
            {
                throw new UpdateException(UpdateProblem.Damaged, "El paquete no es el que se firmó.");
            }
        }
    }

    private static bool IsServer(string repository) => repository.Contains("://", StringComparison.Ordinal);

    private async Task FetchAsync(Uri address, Stream target, long limit, IProgress<double>? progress, CancellationToken cancel)
    {
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        try
        {
            silence.CancelAfter(Silence);
            using var response = await http
                .GetAsync(address, HttpCompletionOption.ResponseHeadersRead, silence.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new UpdateException(UpdateProblem.NothingPublished, $"No existe {address}.");
            }

            response.EnsureSuccessStatusCode();
            var source = await response.Content.ReadAsStreamAsync(silence.Token).ConfigureAwait(false);
            await using (source.ConfigureAwait(false))
            {
                var block = new byte[64 * 1024];
                long total = 0;
                var percent = 0L;
                while (true)
                {
                    silence.CancelAfter(Silence);
                    var read = await ReadAsync(source, block, silence.Token).ConfigureAwait(false);
                    if (read == 0)
                    {
                        break;
                    }

                    total += read;
                    if (total > limit)
                    {
                        throw new UpdateException(UpdateProblem.Damaged, "Es más grande de lo que debería.");
                    }

                    await target.WriteAsync(block.AsMemory(0, read), silence.Token).ConfigureAwait(false);
                    if (total * 100 / limit is var now && now != percent)
                    {
                        percent = now;
                        progress?.Report((double)total / limit);
                    }
                }
            }
        }
        catch (Exception error) when (error is HttpRequestException
            || (error is OperationCanceledException && !cancel.IsCancellationRequested))
        {
            throw new UpdateException(UpdateProblem.NoConnection, "No hay conexión o se ha cortado.", error);
        }
    }

    /// <summary>Un corte a media descarga llega como un error de disco: aquí todavía se sabe que es de la red.</summary>
    private static async Task<int> ReadAsync(Stream source, byte[] block, CancellationToken cancel)
    {
        try
        {
            return await source.ReadAsync(block, cancel).ConfigureAwait(false);
        }
        catch (IOException error)
        {
            throw new UpdateException(UpdateProblem.NoConnection, "Se ha cortado la descarga.", error);
        }
    }
}
