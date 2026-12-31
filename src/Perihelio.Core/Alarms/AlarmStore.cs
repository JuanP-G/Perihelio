using System.Text.Json;
using System.Text.Json.Serialization;

namespace Perihelio.Core.Alarms;

public interface IAlarmStore
{
    IReadOnlyList<Alarm> Load();

    void Save(IReadOnlyList<Alarm> alarms);
}

public sealed class JsonAlarmStore(string path) : IAlarmStore
{
    public IReadOnlyList<Alarm> Load()
    {
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize(stream, AlarmJson.Default.ListAlarm) ?? [];
        }
        catch (JsonException)
        {
            // Se aparta en vez de borrarlo, para poder mirar qué pasó.
            File.Move(path, path + ".roto", overwrite: true);
            return [];
        }
    }

    public void Save(IReadOnlyList<Alarm> alarms) =>
        SafeFile.Write(path, stream => JsonSerializer.Serialize(stream, [.. alarms], AlarmJson.Default.ListAlarm));
}

[JsonSourceGenerationOptions(WriteIndented = true, IgnoreReadOnlyProperties = true)]
[JsonSerializable(typeof(List<Alarm>))]
internal sealed partial class AlarmJson : JsonSerializerContext;
