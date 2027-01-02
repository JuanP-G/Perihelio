using System.Text;

namespace Perihelio.Core.Radio;

public enum StationKind
{
    Music,
    Talk,

    /// <summary>De una comunidad autónoma, que es su apartado.</summary>
    Area,
}

public static class StreamAddress
{
    /// <summary>Si es una lista de trozos de varios segundos, y no una emisión seguida.</summary>
    public static bool IsInPieces(this Uri stream) => stream.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);
}

public sealed class Station(string name, string about, StationKind kind, string section, string address)
{
    private const string Local = "Local";

    private static readonly Dictionary<string, StationKind> Kinds = new()
    {
        ["Música"] = StationKind.Music,
        ["Hablada"] = StationKind.Talk,
        ["Zona"] = StationKind.Area,
    };

    private static readonly Lazy<IReadOnlyList<Station>> Loaded = new(Load);

    /// <summary>Las de <c>emisoras.txt</c>, en su orden. Se leen la primera vez que hacen falta.</summary>
    public static IReadOnlyList<Station> All => Loaded.Value;

    public string Name => name;

    /// <summary>Qué se oye en ella o de qué cadena es.</summary>
    public string About => about;

    public StationKind Kind => kind;

    /// <summary>El apartado de la lista en el que está.</summary>
    public string Section => section;

    // Se monta al usarla: son casi mil y se escucha una.
    public Uri Stream => new(address);

    /// <summary>Lo que hay que saber de ella fuera de su apartado.</summary>
    public string Detail => kind != StationKind.Area ? about : about == Local ? section : $"{about} · {section}";

    /// <summary>Lo que se busca: el nombre sin espacios, tildes ni mayúsculas.</summary>
    private string Key => _key ??= Simplify(name);

    private string? _key;

    public static Station? Find(string? name) => name is null ? null : All.FirstOrDefault(station => station.Name == name);

    /// <summary>Las que contienen lo escrito; primero las que empiezan por ello.</summary>
    public static IEnumerable<Station> Search(string text)
    {
        var key = Simplify(text);
        return key.Length == 0
            ? []
            : All.Where(station => station.Key.Contains(key, StringComparison.Ordinal))
                .OrderBy(station => !station.Key.StartsWith(key, StringComparison.Ordinal))
                .ThenBy(station => station.Kind == StationKind.Area)
                .ThenBy(station => station.Name.Length);
    }

    private static string Simplify(string text)
    {
        var key = new StringBuilder(text.Length);
        foreach (var letter in text)
        {
            if (char.IsLetterOrDigit(letter))
            {
                key.Append(WithoutAccent(char.ToLowerInvariant(letter)));
            }
        }

        return key.ToString();
    }

    /// <summary>Las de las lenguas de aquí. .NET sabe quitar todas, pero solo con los datos de idiomas del sistema.</summary>
    private static char WithoutAccent(char letter) => letter switch
    {
        'á' or 'à' => 'a',
        'é' or 'è' => 'e',
        'í' or 'ï' => 'i',
        'ó' or 'ò' => 'o',
        'ú' or 'ü' => 'u',
        'ñ' => 'n',
        'ç' => 'c',
        _ => letter,
    };

    private static List<Station> Load()
    {
        using var reader = new StreamReader(typeof(Station).Assembly.GetManifestResourceStream("emisoras.txt")!);
        var stations = new List<Station>();
        var (kind, section) = (StationKind.Music, "");
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                var title = line[3..].Split(" / ");
                (kind, section) = (Kinds[title[0]], title[1]);
            }
            else if (line.Length > 0 && line[0] != '#')
            {
                var parts = line.Split(" | ");
                stations.Add(new Station(parts[0], parts[1], kind, section, parts[2]));
            }
        }

        return stations;
    }
}
