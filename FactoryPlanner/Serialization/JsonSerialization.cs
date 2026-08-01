using System.Text.Json;
using System.Text.Json.Serialization;

namespace FactoryPlanner.Serialization;

public static class JsonSerialization {
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web) {
        WriteIndented = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public static string Serialize<T>(T value) {
        return JsonSerializer.Serialize(value, SerializerOptions);
    }

    public static T Deserialize<T>(string json) where T : notnull {
        var value = DeserializeOrNull<T>(json);

        return value is not null
            ? value
            : throw new InvalidDataException(
                $"The JSON document for '{typeof(T).Name}' does not contain a value."
            );
    }

    public static T? DeserializeOrNull<T>(string json) {
        return JsonSerializer.Deserialize<T>(json, SerializerOptions);
    }
}
