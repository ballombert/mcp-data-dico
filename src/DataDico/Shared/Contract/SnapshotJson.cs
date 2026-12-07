using System.Text.Json;
using System.Text.Json.Serialization;

namespace DataDico.Shared.Contract;

public static class SnapshotJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        MaxDepth = 32,
    };

    private static readonly JsonSerializerOptions Compact = new(JsonSerializerDefaults.Web);

    public static async Task<SnapshotDocument> ReadAsync(Stream stream, CancellationToken ct)
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<SnapshotDocument>(stream, Options, ct)
                ?? throw new SnapshotFormatException("Document JSON vide.");
        }
        catch (JsonException ex)
        {
            throw new SnapshotFormatException($"JSON invalide (ligne {ex.LineNumber + 1}).");
        }
    }

    public static async Task WriteAsync(Stream stream, SnapshotDocument document, CancellationToken ct) =>
        await JsonSerializer.SerializeAsync(stream, document, Options, ct);

    public static string ToCanonical<T>(T value) => JsonSerializer.Serialize(value, Compact);

    public static T? FromCanonical<T>(string? json) =>
        string.IsNullOrEmpty(json) ? default : JsonSerializer.Deserialize<T>(json, Compact);
}

public sealed class SnapshotFormatException(string message) : Exception(message);
