using System.Reflection;
using System.Text.RegularExpressions;

namespace Perihelio.Core.Updates;

/// <summary>La versión con la que se ha compilado y de dónde se bajan las siguientes.</summary>
public static partial class AppVersion
{
    private static readonly Assembly Core = typeof(AppVersion).Assembly;

    public static string Current { get; } =
        Core.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>El repositorio de GitHub, «usuario/nombre», o la dirección de un servidor. Se cambia en Directory.Build.props.</summary>
    public static string Repository { get; } =
        Core.GetCustomAttributes<AssemblyMetadataAttribute>().Single(item => item.Key == "UpdateRepository").Value ?? "";

    /// <summary>
    /// Tres números y nada más. La versión acaba siendo el nombre de una carpeta, así que no se acepta
    /// nada que no lo sea claramente.
    /// </summary>
    public static bool TryParse(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (text is null || !ThreeNumbers().IsMatch(text))
        {
            return false;
        }

        version = Version.Parse(text);
        return true;
    }

    [GeneratedRegex(@"\A(0|[1-9][0-9]{0,4})(\.(0|[1-9][0-9]{0,4})){2}\z")]
    private static partial Regex ThreeNumbers();
}
