using System.Text.Json;
using System.Text.Json.Serialization;

namespace CryptoSignals.Mcp;

/// <summary>Serialization for tool results: camelCase, enums as names, so the model reads "Bull" rather than 2.</summary>
internal static class Json
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true,
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
}
