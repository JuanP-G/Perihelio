using Perihelio.Core.Updates;
using Perihelio.Publish;

const string help = """
    Prepara las versiones que se bajan los relojes. No sube nada.

      clave                             Crea la clave con la que se firman. Solo la primera vez.
      preparar <carpeta> [plataforma]   Empaqueta y firma lo que ha dejado «dotnet publish» (linux-musl-arm).
      comprobar [plataforma]            Baja lo publicado y lo comprueba, igual que un reloj.
    """;

try
{
    var repository = FindRepository();
    var publisher = new Publisher(
        repository,
        Environment.GetEnvironmentVariable("PERIHELIO_FIRMA")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".perihelio-firma"));

    switch (args)
    {
        case ["clave"]:
            var password = AskPassword($"Contraseña nueva ({Publisher.MinimumPassword} caracteres o más): ");
            if (password != AskPassword("Repítela: "))
            {
                throw new PublishException("No son iguales.");
            }

            publisher.CreateKey(password);
            Console.WriteLine($"""
                Clave guardada en {publisher.KeyPath}
                Guarda una copia de ese archivo y de la contraseña fuera de este PC: sin ellos, los relojes que ya
                estén instalados no podrán actualizarse solos nunca más. No los subas a GitHub.
                La clave pública ya está apuntada en src/Perihelio.Core/Updates/claves.txt, que sí va al repositorio.
                """);
            return 0;

        case ["preparar", var folder, .. var platform] when platform.Length <= 1:
            var package = publisher.Prepare(folder, platform.FirstOrDefault() ?? "linux-musl-arm", AskPassword("Contraseña de la clave: "));
            Console.WriteLine($"""
                Preparado: {package}
                Firmado:   {ReleaseFeed.FilePath}
                Publica primero el paquete en su release y después sube ese archivo a main, que es lo que miran los relojes.
                """);
            return 0;

        case ["comprobar", .. var platform] when platform.Length <= 1:
            await Verify(platform.FirstOrDefault() ?? "linux-musl-arm");
            return 0;

        default:
            Console.WriteLine(help);
            return args.Length == 0 ? 0 : 1;
    }
}
catch (Exception error) when (error is PublishException or UpdateException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static async Task Verify(string platform)
{
    using var http = ReleaseFeed.CreateClient();
    var feed = new ReleaseFeed(http, AppVersion.Repository, platform, ReleaseFile.TrustedKeys);
    var release = await feed.GetLatestAsync(CancellationToken.None);
    var file = Path.GetTempFileName();
    try
    {
        await feed.DownloadAsync(release, file, null, CancellationToken.None);
    }
    finally
    {
        File.Delete(file);
    }

    Console.WriteLine($"La {release.Version} está bien publicada: firma y paquete correctos.");
}

static string FindRepository()
{
    // El programa se compila dentro del proyecto, así que da igual desde qué carpeta se lance.
    for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
    {
        if (File.Exists(Path.Combine(folder.FullName, "Perihelio.slnx")))
        {
            return folder.FullName;
        }
    }

    throw new PublishException("No encuentro el proyecto: lánzalo con «dotnet run», sin copiarlo a otro sitio.");
}

static string AskPassword(string question)
{
    if (Console.IsInputRedirected)
    {
        throw new PublishException("La contraseña se escribe a mano, en una terminal.");
    }

    Console.Write(question);
    var password = "";
    while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
    {
        password = key.Key == ConsoleKey.Backspace ? password[..^Math.Min(1, password.Length)]
            : char.IsControl(key.KeyChar) ? password
            : password + key.KeyChar;
    }

    Console.WriteLine();
    return password;
}
