using System.Runtime.InteropServices;

namespace Perihelio.Core.Updates;

/// <summary>Busca, comprueba e instala las versiones publicadas.</summary>
/// <param name="folders">Dónde se instalan; null si este programa no se puede cambiar a sí mismo.</param>
/// <param name="version">La que está puesta.</param>
/// <param name="restart">
/// Cierra el programa para que lo vuelva a arrancar arranque.sh, ya con la versión nueva.
/// </param>
public sealed class OnlineUpdater(ReleaseFeed feed, VersionFolders? folders, string version, Action restart)
    : IUpdater, IDisposable
{
    private readonly CancellationTokenSource _closing = new();
    private Release? _release;

    public event EventHandler? Changed;

    public UpdateState State { get; private set; } =
        feed.IsConfigured && folders is not null ? UpdateState.NotChecked : UpdateState.NoSource;

    public UpdateProblem Problem { get; private set; }

    public string Version => version;

    public string? NewVersion => _release?.Version;

    public IReadOnlyList<string> News => _release?.News ?? [];

    public double Progress { get; private set; }

    /// <summary>El de verdad: con el repositorio y las claves con los que se compiló.</summary>
    public static OnlineUpdater Create(Action restart) => new(
        new ReleaseFeed(ReleaseFeed.CreateClient(), AppVersion.Repository, RuntimeInformation.RuntimeIdentifier, ReleaseFile.TrustedKeys),
        VersionFolders.Find(Environment.GetEnvironmentVariable(VersionFolders.RootVariable)),
        AppVersion.Current,
        restart);

    public async void Check()
    {
        if (State is UpdateState.NoSource or UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing
            or UpdateState.Installed)
        {
            return;
        }

        _release = null;
        Set(UpdateState.Checking);
        await Run(UpdateState.Failed, async () =>
        {
            var latest = await feed.GetLatestAsync(_closing.Token);
            if (!IsNewer(latest.Version))
            {
                Set(UpdateState.UpToDate);
                return;
            }

            _release = latest;
            Set(latest.Version == folders!.Discarded ? UpdateState.Discarded : UpdateState.Available);
        });
    }

    public async void Install()
    {
        if (State != UpdateState.Available || _release is not { } release)
        {
            return;
        }

        Progress = 0;
        Set(UpdateState.Downloading);
        var progress = new Progress<double>(value =>
        {
            if (State == UpdateState.Downloading)
            {
                Progress = value;
                Set(UpdateState.Downloading);
            }
        });
        await Run(UpdateState.InstallFailed, async () =>
        {
            await folders!.InstallAsync(
                release,
                path => feed.DownloadAsync(release, path, progress, _closing.Token),
                () => Set(UpdateState.Installing),
                _closing.Token);
            Set(UpdateState.Installed);
        });
    }

    public void Restart()
    {
        if (State == UpdateState.Installed)
        {
            restart();
        }
    }

    public void Confirm()
    {
        try
        {
            folders?.Confirm(version);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Sin confirmar, arranque.sh vuelve a la anterior: es lo prudente si no se puede ni escribir.
        }
    }

    /// <summary>Deja a medias lo que esté haciendo y no avisa de nada más.</summary>
    public void Dispose()
    {
        Changed = null;
        _closing.Cancel();
    }

    private bool IsNewer(string other) =>
        AppVersion.TryParse(other, out var theirs) && AppVersion.TryParse(version, out var ours) && theirs > ours;

    private async Task Run(UpdateState onFailure, Func<Task> action)
    {
        Problem = UpdateProblem.None;
        try
        {
            await action();
        }
        catch (UpdateException error)
        {
            Problem = error.Problem;
            Set(onFailure);
        }
        catch (InvalidDataException)
        {
            Problem = UpdateProblem.Damaged;
            Set(onFailure);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Problem = UpdateProblem.Storage;
            Set(onFailure);
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
        }
    }

    private void Set(UpdateState state)
    {
        State = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
