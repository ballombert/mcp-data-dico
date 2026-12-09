using System.Text.Json;
using System.Text.Json.Serialization;

namespace DataDico.Shared.Mcp;

public static class McpJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        WriteIndented = false,
    };
}
