namespace Perihelio.Core.Updates;

/// <summary>Las novedades de cada versión, de NOVEDADES.md: «## 0.3.0» y, debajo, una por línea con «- ».</summary>
public static class ReleaseNotes
{
    /// <summary>De la más nueva a la más antigua, como están en el archivo.</summary>
    public static IReadOnlyList<(string Version, IReadOnlyList<string> News)> Parse(string text)
    {
        List<(string, IReadOnlyList<string>)> versions = [];
        List<string>? news = null;
        foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                news = [];
                versions.Add((line[3..].Trim(), news));
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                news?.Add(line[2..].Trim());
            }
        }

        return versions;
    }
}
