using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using Perihelio.Core.Updates;

namespace Perihelio.Desktop;

/// <summary>Lo que se va a encontrar el reloj al buscar una versión.</summary>
public enum UpdateScenario
{
    New,
    None,
    InstallFails,
    NoWifi,
    NotSigned,
    NoSource,
}

/// <summary>
/// El actualizador de verdad con un GitHub de mentira: busca, comprueba la firma, baja e instala en una carpeta
/// temporal igual que lo hará el reloj. Lo único falso es lo que se publica, que es un paquete de relleno
/// firmado con una clave de usar y tirar. Las novedades son las de NOVEDADES.md.
/// </summary>
public sealed class SimulatedUpdater : IUpdater, IDisposable
{
    private const string Repository = "simulador/perihelio";
    private const string Platform = "simulador";
    private const int PackageBytes = 4 * 1024 * 1024;

    private static readonly IReadOnlyList<(string Version, IReadOnlyList<string> News)> Notes = ReadNotes();

    private readonly double _speed;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "Perihelio-simulador", Guid.NewGuid().ToString("N"));
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private UpdateScenario _scenario;
    private OnlineUpdater _updater;

    /// <param name="speed">Las pruebas lo bajan para no esperar.</param>
    public SimulatedUpdater(double speed = 1)
    {
        _speed = speed;
        _updater = Prepare(UpdateScenario.New);
    }

    public event EventHandler? Changed;

    /// <summary>Ha terminado de instalar y toca reiniciar.</summary>
    public event EventHandler? RestartNeeded;

    /// <summary>Lo que pasa apagado al reiniciarse.</summary>
    public TimeSpan OffTime => TimeSpan.FromSeconds(_speed);

    public UpdateScenario Scenario
    {
        get => _scenario;
        set
        {
            if (value != _scenario)
            {
                _updater.Dispose();
                _updater = Prepare(value);
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public UpdateState State => _updater.State;

    public UpdateProblem Problem => _updater.Problem;

    public string Version => _updater.Version;

    public string? NewVersion => _updater.NewVersion;

    public IReadOnlyList<string> News => _updater.News;

    public double Progress => _updater.Progress;

    public void Check() => _updater.Check();

    public void Install() => _updater.Install();

    public void Restart() => _updater.Restart();

    public void Confirm() => _updater.Confirm();

    public void Dispose()
    {
        _updater.Dispose();
        _key.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // Estaba a media instalación: es una carpeta temporal.
        }
    }

    /// <summary>
    /// Deja instalada la versión anterior a esta y publica esta, para ver sus novedades de verdad. Si no hay nada
    /// nuevo que encontrar, la instalada ya es esta.
    /// </summary>
    private OnlineUpdater Prepare(UpdateScenario scenario)
    {
        _scenario = scenario;
        var (latest, news) = Notes[0];
        var installed = scenario is UpdateScenario.None or UpdateScenario.NoSource ? latest : Notes[1].Version;
        var folders = new VersionFolders(Path.Combine(_root, Guid.NewGuid().ToString("N")));
        folders.Start(installed);

        var package = CreatePackage();
        var release = new Release(latest, Platform, news, package.Length, Convert.ToHexStringLower(SHA256.HashData(package)));
        using var stranger = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var file = ReleaseFile.Write(release, scenario == UpdateScenario.NotSigned ? stranger : _key);
        if (scenario == UpdateScenario.InstallFails)
        {
            package[package.Length / 2] ^= 1;
        }

        var http = new HttpClient(new FakeGitHub(scenario == UpdateScenario.NoWifi, file, package, _speed));
        string[] keys = scenario == UpdateScenario.NoSource ? [] : [Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo())];
        return Run(new ReleaseFeed(http, Repository, Platform, keys), folders, installed);
    }

    private OnlineUpdater Run(ReleaseFeed feed, VersionFolders folders, string version)
    {
        var updater = new OnlineUpdater(feed, folders, version, () => Reboot(feed, folders));
        updater.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        return updater;
    }

    /// <summary>Lo que haría arranque.sh: empezar de nuevo, ya con la versión instalada.</summary>
    private void Reboot(ReleaseFeed feed, VersionFolders folders)
    {
        var version = _updater.NewVersion!;
        _updater.Dispose();
        _updater = Run(feed, folders, version);
        _scenario = UpdateScenario.None;
        RestartNeeded?.Invoke(this, EventArgs.Empty);
    }

    private static byte[] CreatePackage()
    {
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var program = zip.CreateEntry(VersionFolders.Program, CompressionLevel.NoCompression).Open();
            program.Write(RandomNumberGenerator.GetBytes(PackageBytes));
        }

        return file.ToArray();
    }

    private static IReadOnlyList<(string Version, IReadOnlyList<string> News)> ReadNotes()
    {
        using var reader = new StreamReader(typeof(SimulatedUpdater).Assembly.GetManifestResourceStream("NOVEDADES.md")!);
        return ReleaseNotes.Parse(reader.ReadToEnd());
    }

    /// <summary>Contesta lo que contestaría GitHub, con lo que tardaría una conexión normalita.</summary>
    private sealed class FakeGitHub(bool isDown, byte[] file, byte[] package, double speed) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            await Task.Delay(TimeSpan.FromSeconds(1.5 * speed), cancel);
            if (isDown)
            {
                throw new HttpRequestException("Sin conexión, como se ha pedido en el simulador.");
            }

            Stream body = request.RequestUri == ReleaseFeed.FileAddress(Repository)
                ? new MemoryStream(file)
                : new SlowStream(package, TimeSpan.FromSeconds(5 * speed));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body) };
        }
    }

    /// <summary>Reparte la lectura para que se vea avanzar la barra.</summary>
    private sealed class SlowStream(byte[] content, TimeSpan length) : MemoryStream(content)
    {
        private const int Steps = 50;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var step = (int)(Length / Steps);
            if (Position / step != (Position + buffer.Length) / step)
            {
                await Task.Delay(length / Steps, cancellationToken);
            }

            return Read(buffer.Span);
        }
    }
}
