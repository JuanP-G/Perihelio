namespace Perihelio.Core.Weather;

public sealed record City(string Name, double Latitude, double Longitude)
{
    /// <summary>
    /// Las capitales de provincia y las dos ciudades autónomas. Van dentro del programa para poder elegir
    /// tocando una lista, sin teclado y sin preguntar a ningún servicio dónde vives.
    /// </summary>
    public static readonly IReadOnlyList<City> All =
    [
        new("A Coruña", 43.37, -8.40),
        new("Albacete", 38.99, -1.86),
        new("Alicante", 38.35, -0.48),
        new("Almería", 36.84, -2.46),
        new("Ávila", 40.66, -4.70),
        new("Badajoz", 38.88, -6.97),
        new("Barcelona", 41.39, 2.17),
        new("Bilbao", 43.26, -2.93),
        new("Burgos", 42.34, -3.70),
        new("Cáceres", 39.48, -6.37),
        new("Cádiz", 36.53, -6.29),
        new("Castellón", 39.99, -0.04),
        new("Ceuta", 35.89, -5.32),
        new("Ciudad Real", 38.99, -3.93),
        new("Córdoba", 37.89, -4.78),
        new("Cuenca", 40.07, -2.14),
        new("Girona", 41.98, 2.82),
        new("Granada", 37.18, -3.60),
        new("Guadalajara", 40.63, -3.17),
        new("Huelva", 37.26, -6.95),
        new("Huesca", 42.14, -0.41),
        new("Jaén", 37.77, -3.79),
        new("Las Palmas", 28.12, -15.44),
        new("León", 42.60, -5.57),
        new("Lleida", 41.62, 0.62),
        new("Logroño", 42.47, -2.45),
        new("Lugo", 43.01, -7.56),
        new("Madrid", 40.42, -3.70),
        new("Málaga", 36.72, -4.42),
        new("Melilla", 35.29, -2.94),
        new("Murcia", 37.98, -1.13),
        new("Ourense", 42.34, -7.86),
        new("Oviedo", 43.36, -5.85),
        new("Palencia", 42.01, -4.53),
        new("Palma", 39.57, 2.65),
        new("Pamplona", 42.82, -1.64),
        new("Pontevedra", 42.43, -8.64),
        new("Salamanca", 40.97, -5.66),
        new("San Sebastián", 43.32, -1.98),
        new("Santa Cruz de Tenerife", 28.46, -16.25),
        new("Santander", 43.46, -3.80),
        new("Segovia", 40.95, -4.12),
        new("Sevilla", 37.39, -5.98),
        new("Soria", 41.76, -2.46),
        new("Tarragona", 41.12, 1.25),
        new("Teruel", 40.34, -1.11),
        new("Toledo", 39.86, -4.02),
        new("Valencia", 39.47, -0.38),
        new("Valladolid", 41.65, -4.72),
        new("Vitoria", 42.85, -2.67),
        new("Zamora", 41.50, -5.75),
        new("Zaragoza", 41.65, -0.88),
    ];
}

public interface ICityStore
{
    City? Load();

    void Save(City city);
}

/// <summary>Guarda solo el nombre: las coordenadas salen de la lista.</summary>
public sealed class FileCityStore(string path) : ICityStore
{
    public City? Load()
    {
        var name = File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        return City.All.FirstOrDefault(city => city.Name == name);
    }

    public void Save(City city) => SafeFile.Write(path, stream =>
    {
        using var writer = new StreamWriter(stream, leaveOpen: true);
        writer.Write(city.Name);
    });
}
