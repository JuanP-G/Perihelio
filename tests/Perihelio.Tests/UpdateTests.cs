using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Perihelio.Core.Alarms;
using Perihelio.Core.Radio;
using Perihelio.Core.Settings;
using Perihelio.Core.Updates;
using Perihelio.Desktop;
using Perihelio.Publish;

namespace Perihelio.Tests;

/// <summary>
/// Una actualización de principio a fin, con las piezas de verdad: el programa que prepara y firma, el que baja e
/// instala y el guion que arranca. Solo GitHub y el propio reloj son de mentira.
/// </summary>
public sealed class UpdateTests : IDisposable
{
    private const string Password = "una contraseña larga";
    private const string Old = "0.2.0";
    private static readonly string New = AppVersion.Current;

    /// <summary>Sigue en marcha hasta que la prueba borra su carpeta.</summary>
    private const string Runs = "while [ -d \"$PERIHELIO_PRUEBA/perihelio\" ]; do sleep 1; done";

    private readonly string _root = Directory.CreateTempSubdirectory("perihelio-").FullName;
    private readonly FakeGitHub _github = new();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task New_version_is_installed_started_and_kept()
    {
        Publish(Runs);
        var updater = Installed();
        await Finish(updater, updater.Check);
        Assert.Equal(UpdateState.Available, updater.State);
        Assert.Equal(New, updater.NewVersion);
        Assert.Equal(["Primera cosa nueva", "Segunda cosa nueva"], updater.News);

        await Finish(updater, updater.Install);
        Assert.Equal((UpdateState.Installed, 1.0), (updater.State, updater.Progress));
        Assert.Equal($"actual={Old}\nprueba={New}\nintentos=0\ndescartada=\n", State());

        using var clock = StartClock(wait: 30);
        await Until(() => Starts().Contains(New));
        new VersionFolders(Clock).Confirm(New);
        Assert.StartsWith($"actual={New}\nprueba=\n", State(), StringComparison.Ordinal);
        await Task.Delay(1500);
        Assert.Equal([New], Starts());
    }

    [Theory]
    [InlineData("exit 1")]
    [InlineData(Runs)] // Se queda colgada: tampoco vale.
    public async Task Version_that_does_not_work_is_left_for_the_previous_one(string program)
    {
        Publish(program);
        var updater = Installed();
        await Finish(updater, updater.Check);
        await Finish(updater, updater.Install);

        using var clock = StartClock(wait: 3);
        await Until(() => Starts().LastOrDefault() == Old);
        Assert.Equal([New, New, New, Old], Starts());
        Assert.Equal($"actual={Old}\nprueba=\nintentos=0\ndescartada={New}\n", State());

        // Y no se vuelve a ofrecer, o la instalaría cada noche.
        var again = Updater();
        await Finish(again, again.Check);
        Assert.Equal(UpdateState.Discarded, again.State);
    }

    /// <summary>Un paquete que se ha estropeado después de instalarlo cuenta como uno que no funciona.</summary>
    [Fact]
    public async Task Package_that_cannot_be_opened_is_left_for_the_previous_one()
    {
        Publish(Runs);
        var updater = Installed();
        await Finish(updater, updater.Check);
        await Finish(updater, updater.Install);
        File.WriteAllText(Path.Combine(Clock, "versiones", New + ".zip"), "roto");

        using var clock = StartClock(wait: 1);
        await Until(() => Starts().Length > 0);
        Assert.Equal([Old], Starts());
        Assert.Equal($"actual={Old}\nprueba=\nintentos=0\ndescartada={New}\n", State());
    }

    [Fact]
    public void Another_server_can_have_the_versions()
    {
        var release = new Release(New, "linux-arm", [], 1, "");
        Assert.Equal("http://10.0.2.2:80/version.txt", ReleaseFeed.FileAddress("http://10.0.2.2:80").OriginalString);
        Assert.Equal($"http://10.0.2.2:80/{release.PackageName}", ReleaseFeed.PackageAddress("http://10.0.2.2:80", release).OriginalString);
    }

    /// <summary>Sin sitio en el disco: ni se queda sin arrancar ni prueba la nueva sin fin.</summary>
    [Fact]
    public async Task Working_version_starts_even_if_nothing_can_be_written()
    {
        Publish(Runs);
        var updater = Installed();
        await Finish(updater, updater.Check);
        await Finish(updater, updater.Install);
        var before = State();
        Directory.CreateDirectory(Path.Combine(Clock, "estado.nuevo"));

        using var clock = StartClock(wait: 1);
        await Until(() => Starts().Length > 0);
        await Task.Delay(3000);
        Assert.Equal([Old], Starts());
        Assert.Equal(before, State());
    }

    [Fact]
    public async Task Altered_file_or_another_signature_is_not_trusted()
    {
        Publish("");
        var good = _github.File!;
        _github.File = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(good).Replace(New, "0.9.0", StringComparison.Ordinal));
        await Fails(UpdateProblem.NotTrusted);

        using var stranger = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        _github.File = ReleaseFile.Write(ReleaseFile.Read(good, Keys()), stranger);
        await Fails(UpdateProblem.NotTrusted);

        _github.File = [];
        await Fails(UpdateProblem.NotTrusted);
        _github.File = new byte[ReleaseFile.MaxBytes + 1];
        await Fails(UpdateProblem.Damaged);
        _github.File = null;
        await Fails(UpdateProblem.NothingPublished);
        _github.IsDown = true;
        await Fails(UpdateProblem.NoConnection);

        async Task Fails(UpdateProblem problem)
        {
            var updater = Installed();
            await Finish(updater, updater.Check);
            Assert.Equal((UpdateState.Failed, problem), (updater.State, updater.Problem));
        }
    }

    [Fact]
    public async Task Only_a_newer_version_for_this_clock_is_offered()
    {
        Publish("");
        var same = Installed(New);
        await Finish(same, same.Check);
        Assert.Equal(UpdateState.UpToDate, same.State);
        var newer = Installed("0.10.0"); // Por números, no por letras.
        await Finish(newer, newer.Check);
        Assert.Equal(UpdateState.UpToDate, newer.State);
        var other = Installed(platform: "linux-arm");
        await Finish(other, other.Check);
        Assert.Equal(UpdateProblem.NotTrusted, other.Problem);
    }

    [Fact]
    public async Task Bad_or_cut_download_leaves_everything_as_it_was()
    {
        Publish("");
        var good = _github.Package!;
        await Fails([.. good[..^1], (byte)(good[^1] ^ 1)], UpdateProblem.Damaged);
        await Fails([.. good, 0], UpdateProblem.Damaged);
        await Fails(good[..^1], UpdateProblem.Damaged);
        _github.CutsPackage = true;
        await Fails(good, UpdateProblem.NoConnection);
        _github.CutsPackage = false;

        // Restos de un apagón a media instalación: la siguiente los quita.
        var updater = Installed();
        File.WriteAllText(Path.Combine(Clock, "versiones", New + ".zip.nueva"), "resto");
        File.WriteAllText(Path.Combine(Clock, "versiones", New + ".zip"), "resto");
        _github.Package = good;
        await Finish(updater, updater.Check);
        await Finish(updater, updater.Install);
        Assert.Equal(UpdateState.Installed, updater.State);
        Assert.Equal([Old, New], Versions());

        async Task Fails(byte[] package, UpdateProblem problem)
        {
            _github.Package = package;
            var updater = Installed();
            await Finish(updater, updater.Check);
            await Finish(updater, updater.Install);
            Assert.Equal((UpdateState.InstallFailed, problem), (updater.State, updater.Problem));
            Assert.Equal([Old], Versions());
            Assert.StartsWith($"actual={Old}\nprueba=\n", State(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Package_cannot_write_outside_its_folder()
    {
        Installed();
        var release = new Release(New, "linux-arm64", ["Algo"], 1, new string('0', 64));
        await Assert.ThrowsAsync<InvalidDataException>(() => new VersionFolders(Clock).InstallAsync(
            release,
            path =>
            {
                using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
                zip.CreateEntry("../../estado").Open().Dispose();
                return Task.CompletedTask;
            },
            () => { },
            CancellationToken.None));
        Assert.StartsWith($"actual={Old}\n", State(), StringComparison.Ordinal);
    }

    [Fact]
    public void Folders_are_only_found_when_the_clock_has_been_installed()
    {
        Installed();
        Assert.NotNull(VersionFolders.Find(Clock));
        Assert.Null(VersionFolders.Find(AppContext.BaseDirectory));
        Assert.Null(VersionFolders.Find(null));
    }

    [Fact]
    public void Publisher_refuses_what_a_clock_would_not_like()
    {
        var publisher = CreateProject();
        Assert.Throws<PublishException>(() => publisher.CreateKey("123"));
        CreateProgram("");
        publisher.CreateKey(Password);
        Assert.Throws<PublishException>(() => publisher.Prepare(Path.Combine(_root, "compilado"), "linux-arm64", Password)); // Sin la clave.
        Assert.Throws<PublishException>(() => publisher.CreateKey(Password));
        Assert.DoesNotContain("BEGIN PRIVATE KEY", File.ReadAllText(publisher.KeyPath), StringComparison.Ordinal);

        var program = CreateProgram("");
        Assert.Throws<PublishException>(() => publisher.Prepare(program, "linux-arm64", "otra contraseña"));
        Assert.Throws<PublishException>(() => publisher.Prepare(_root, "linux-arm64", Password));
        var notes = File.ReadAllText(Path.Combine(Project, "NOVEDADES.md"));
        File.WriteAllText(Path.Combine(Project, "NOVEDADES.md"), "## 0.1.0\n- Otra cosa\n");
        Assert.Throws<PublishException>(() => publisher.Prepare(program, "linux-arm64", Password));
        File.WriteAllText(Path.Combine(Project, "NOVEDADES.md"), notes);
        publisher.Prepare(program, "linux-arm64", Password);
        Assert.Throws<PublishException>(() => publisher.Prepare(program, "linux-arm64", Password)); // Ya está esa versión.
    }

    /// <summary>Las novedades de verdad tienen que caber y empezar por la versión que se está haciendo.</summary>
    [Fact]
    public void Release_notes_are_ready_for_this_version()
    {
        using var reader = new StreamReader(typeof(SimulatedUpdater).Assembly.GetManifestResourceStream("NOVEDADES.md")!);
        var notes = ReleaseNotes.Parse(reader.ReadToEnd());
        Assert.Equal(AppVersion.Current, notes[0].Version);
        Assert.All(notes, entry =>
        {
            Assert.InRange(entry.News.Count, 1, Publisher.MaxNews);
            Assert.All(entry.News, line => Assert.InRange(line.Length, 1, Publisher.MaxNewsLength));
        });
    }

    [Theory]
    [InlineData("1.2.3", true)]
    [InlineData("1.2", false)]
    [InlineData("1.2.3.4", false)]
    [InlineData("01.2.3", false)]
    [InlineData("1.2.3\n", false)]
    [InlineData("../1.2.3", false)]
    [InlineData(null, false)]
    public void Version_is_three_numbers_and_nothing_else(string? text, bool isVersion) =>
        Assert.Equal(isVersion, AppVersion.TryParse(text, out _));

    [Theory]
    [InlineData(2, 0, false, true, false)] // Antes de la madrugada, no.
    [InlineData(4, 9, false, true, true)]
    [InlineData(4, 4, false, true, false)] // Con una alarma a las 4:30, no.
    [InlineData(4, 9, true, true, false)] // Con la radio puesta, tampoco.
    [InlineData(4, 9, false, false, false)] // Sin saber si la hora está bien, tampoco.
    public void At_night_it_installs_without_getting_in_the_way(
        int hour, int alarmHour, bool radioOn, bool isTimeSynced, bool installs)
    {
        var test = new Schedule(ManualTime.At(2026, 12, 31, hour, 0), alarmHour);
        test.Hardware.IsTimeSynced = isTimeSynced;
        if (radioOn)
        {
            test.Radio.Play(Station.All[0]);
        }

        test.Tick(3);
        Assert.Equal(installs ? 1 : 0, test.Updater.Installs);
        Assert.InRange(test.Updater.Checks, 0, 1);

        // Alguien pone la radio mientras se instala: no se le corta.
        if (installs)
        {
            test.Updater.State = UpdateState.Installed;
            test.Radio.Play(Station.All[0]);
            test.Tick(1);
            Assert.Equal(0, test.Updater.Restarts);
            test.Radio.Stop();
            test.Tick(1);
            Assert.Equal(1, test.Updater.Restarts);
        }
    }

    [Fact]
    public void It_restarts_as_soon_as_no_alarm_is_near()
    {
        var test = new Schedule(ManualTime.At(2026, 12, 31, 12, 20), alarmHour: 12);
        test.Updater.State = UpdateState.Installed;
        test.Tick(1);
        Assert.Equal(0, test.Updater.Restarts);
        test.Time.Now += TimeSpan.FromMinutes(10);
        test.Alarms.Tick();
        Assert.True(test.Alarms.IsRinging);
        test.Tick(1);
        test.Alarms.Snooze();
        test.Tick(1);
        Assert.Equal(0, test.Updater.Restarts);
        test.Alarms.Stop();
        test.Tick(1);
        Assert.Equal(1, test.Updater.Restarts);
    }

    [Fact]
    public void It_looks_for_versions_during_the_day_but_does_not_install_them()
    {
        var test = new Schedule(ManualTime.At(2026, 12, 31, 12, 0), alarmHour: 9);
        test.Tick(1);
        Assert.Equal(0, test.Updater.Checks);
        test.Time.Now += UpdateSchedule.TrialLength;
        test.Tick(3);
        Assert.Equal((1, 0, UpdateState.Available), (test.Updater.Checks, test.Updater.Installs, test.Updater.State));

        // Si no hay nada nuevo, vuelve a mirar a las seis horas.
        test.Updater.State = UpdateState.UpToDate;
        test.Time.Now += UpdateSchedule.CheckEvery - TimeSpan.FromMinutes(1);
        test.Tick(1);
        Assert.Equal(1, test.Updater.Checks);
        test.Time.Now += TimeSpan.FromMinutes(1);
        test.Tick(3);
        Assert.Equal(2, test.Updater.Checks);
    }

    [Fact]
    public void Version_is_confirmed_once_after_a_minute()
    {
        var test = new Schedule(ManualTime.At(2026, 12, 31, 12, 0), alarmHour: 9);
        test.Tick(1);
        Assert.Equal(0, test.Updater.Confirmations);
        test.Time.Now += UpdateSchedule.TrialLength;
        test.Tick(2);
        Assert.Equal(1, test.Updater.Confirmations);
    }

    private string Project => Path.Combine(_root, "proyecto");

    private string Clock => Path.Combine(_root, "perihelio");

    /// <summary>Lo justo del proyecto para poder publicar desde él.</summary>
    private Publisher CreateProject()
    {
        var updates = Directory.CreateDirectory(Path.Combine(Project, "src", "Perihelio.Core", "Updates")).FullName;
        File.WriteAllText(Path.Combine(updates, "claves.txt"), "# Ninguna\n");
        File.WriteAllText(
            Path.Combine(Project, "NOVEDADES.md"),
            $"# Novedades\n\n## {New}\n\n- Primera cosa nueva\n- Segunda cosa nueva\n\n## {Old}\n\n- Lo de antes\n");
        return new Publisher(Project, Path.Combine(_root, "firma"));
    }

    /// <summary>Un reloj que solo apunta qué versión se ha arrancado y después hace lo que se le diga.</summary>
    private string CreateProgram(string script)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "compilado")).FullName;
        WriteProgram(folder, New, script);

        // La clave de la prueba, como si se hubiera compilado con ella.
        File.WriteAllBytes(
            Path.Combine(folder, "Perihelio.Core.dll"),
            [.. File.ReadAllBytes(typeof(AppVersion).Assembly.Location), .. Encoding.ASCII.GetBytes(string.Concat(Keys()))]);
        return folder;
    }

    private static void WriteProgram(string folder, string version, string script) => File.WriteAllText(
        Path.Combine(folder, VersionFolders.Program), $"#!/bin/sh\necho {version} >> \"$PERIHELIO_PRUEBA/arranques\"\n{script}\n");

    private void Publish(string script)
    {
        var publisher = CreateProject();
        publisher.CreateKey(Password);
        var package = publisher.Prepare(CreateProgram(script), "linux-arm64", Password);
        _github.Package = File.ReadAllBytes(package);
        _github.File = File.ReadAllBytes(Path.Combine(Project, ReleaseFeed.FilePath));
    }

    private string[] Keys() =>
        ReleaseFile.ParseKeys(File.ReadAllText(Path.Combine(Project, "src", "Perihelio.Core", "Updates", "claves.txt")));

    private OnlineUpdater Installed(string version = Old, string platform = "linux-arm64")
    {
        if (Directory.Exists(Clock))
        {
            Directory.Delete(Clock, recursive: true);
        }

        new VersionFolders(Clock).Start(version);
        var folder = Directory.CreateDirectory(Path.Combine(_root, "primera")).FullName;
        WriteProgram(folder, version, Runs);
        ZipFile.CreateFromDirectory(folder, Path.Combine(Clock, "versiones", version + ".zip"));

        return Updater(version, platform);
    }

    private OnlineUpdater Updater(string version = Old, string platform = "linux-arm64") => new(
        new ReleaseFeed(new HttpClient(_github, disposeHandler: false), "alguien/perihelio", platform, Directory.Exists(Project) ? Keys() : ["x"]),
        new VersionFolders(Clock), version, () => { });

    private string State() => File.ReadAllText(Path.Combine(Clock, "estado"));

    private string[] Versions() =>
        [.. Directory.GetFiles(Path.Combine(Clock, "versiones")).Select(file => Path.GetFileNameWithoutExtension(file)).Order()];

    private string[] Starts()
    {
        try
        {
            return File.ReadAllLines(Path.Combine(_root, "arranques"));
        }
        catch (IOException)
        {
            return []; // Aún no está, o se está escribiendo.
        }
    }

    private static async Task Finish(OnlineUpdater updater, Action start)
    {
        start();
        await Until(() => updater.State is not (UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing));
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 1000 && !condition(); i++)
        {
            await Task.Delay(20);
        }

        Assert.True(condition(), "No ha pasado a tiempo.");
    }

    private Shell StartClock(int wait) => new(_root, Clock, wait);

    /// <summary>arranque.sh de verdad, lanzado otra vez cada vez que termina. En Windows, con el sh que trae Git.</summary>
    private sealed class Shell : IDisposable
    {
        private readonly Process _process;

        public Shell(string folder, string clock, int wait)
        {
            var git = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "bin", "sh.exe");
            var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? git : "/bin/sh")
            {
                ArgumentList =
                {
                    "-c", "while [ -d \"$1\" ]; do sh \"$0\" \"$1\" \"$2\"; sleep 0.2; done",
                    Path.Combine(AppContext.BaseDirectory, "arranque.sh").Replace('\\', '/'), clock.Replace('\\', '/'),
                    Path.Combine(folder, "memoria").Replace('\\', '/'),
                },
                CreateNoWindow = true,
            };
            start.Environment["PERIHELIO_ESPERA"] = $"{wait}";
            start.Environment["PERIHELIO_PRUEBA"] = folder.Replace('\\', '/');
            _process = Process.Start(start)!;
        }

        public void Dispose()
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit();
            _process.Dispose();
        }
    }

    private sealed class FakeGitHub : HttpMessageHandler
    {
        public byte[]? File { get; set; }

        public byte[]? Package { get; set; }

        public bool IsDown { get; set; }

        public bool CutsPackage { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            if (IsDown)
            {
                throw new HttpRequestException("Sin conexión.");
            }

            var isFile = request.RequestUri!.AbsoluteUri
                == "https://raw.githubusercontent.com/alguien/perihelio/main/actualizacion/version.txt";
            var isPackage = request.RequestUri.AbsoluteUri
                == $"https://github.com/alguien/perihelio/releases/download/v{New}/perihelio-{New}-linux-arm64.zip";
            Assert.True(isFile || isPackage);
            return Task.FromResult((isFile ? File : Package) is { } content
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(isPackage && CutsPackage ? new CutStream(content) : new MemoryStream(content)),
                }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private sealed class CutStream(byte[] content) : MemoryStream(content)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Position == 0 ? base.ReadAsync(buffer[..10], cancellationToken) : throw new IOException("Cortado.");
    }

    private sealed class Schedule
    {
        private readonly UpdateSchedule _schedule;

        public Schedule(ManualTime time, int alarmHour)
        {
            Time = time;
            Alarms = new AlarmEngine(time, new MemoryStore([Make.Alarm(alarmHour, 30, WeekDays.All)]));
            _schedule = new UpdateSchedule(
                time, Updater, new Preferences(time, new MemorySettings()), Alarms, Radio, Hardware);
        }

        public ManualTime Time { get; }

        public AlarmEngine Alarms { get; }

        public FakeRadio Radio { get; } = new();

        public SimulatedHardware Hardware { get; } = new();

        public FakeUpdater Updater { get; } = new();

        public void Tick(int times)
        {
            for (var i = 0; i < times; i++)
            {
                _schedule.Tick();
            }
        }
    }

    private sealed class FakeUpdater : IUpdater
    {
        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public UpdateState State { get; set; } = UpdateState.NotChecked;

        public UpdateProblem Problem => UpdateProblem.None;

        public string Version => Old;

        public string? NewVersion => New;

        public IReadOnlyList<string> News => [];

        public double Progress => 0;

        public int Checks { get; private set; }

        public int Installs { get; private set; }

        public int Restarts { get; private set; }

        public int Confirmations { get; private set; }

        public void Check() => (Checks, State) = (Checks + 1, UpdateState.Available);

        public void Install() => (Installs, State) = (Installs + 1, UpdateState.Installing);

        public void Restart() => Restarts++;

        public void Confirm() => Confirmations++;
    }
}
