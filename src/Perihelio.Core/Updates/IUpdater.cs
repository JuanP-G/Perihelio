namespace Perihelio.Core.Updates;

public enum UpdateState
{
    /// <summary>No hay de dónde bajar versiones, o falta la clave para comprobarlas.</summary>
    NoSource,

    /// <summary>Se puede buscar, pero aún no se ha hecho.</summary>
    NotChecked,
    Checking,
    UpToDate,
    Available,
    Downloading,
    Installing,

    /// <summary>Instalada: empezará a usarse al reiniciar.</summary>
    Installed,

    /// <summary>La última publicada ya se probó aquí, no arrancó y se volvió a la anterior.</summary>
    Discarded,

    /// <summary>No se ha podido buscar.</summary>
    Failed,

    /// <summary>No se ha podido bajar o instalar: sigue la versión que había.</summary>
    InstallFailed,
}

/// <summary>Por qué ha fallado.</summary>
public enum UpdateProblem
{
    None,
    NoConnection,
    NothingPublished,

    /// <summary>La firma no es de quien publica el reloj, o el archivo no se entiende.</summary>
    NotTrusted,

    /// <summary>Lo descargado no es lo que se firmó.</summary>
    Damaged,

    /// <summary>No se ha podido escribir en el reloj.</summary>
    Storage,
}

public interface IUpdater
{
    /// <summary>Ha cambiado algo. Llega en el hilo desde el que se llamó.</summary>
    event EventHandler? Changed;

    UpdateState State { get; }

    UpdateProblem Problem { get; }

    /// <summary>La versión que está puesta.</summary>
    string Version { get; }

    /// <summary>La que se puede instalar o se está instalando, si hay.</summary>
    string? NewVersion { get; }

    /// <summary>Lo que trae esa versión, en frases cortas.</summary>
    IReadOnlyList<string> News { get; }

    /// <summary>Cuánto se ha bajado, de 0 a 1.</summary>
    double Progress { get; }

    void Check();

    void Install();

    /// <summary>Reinicia para usar la que se ha instalado.</summary>
    void Restart();

    /// <summary>Esta versión lleva un rato funcionando: ya no hace falta volver a la anterior.</summary>
    void Confirm();
}
