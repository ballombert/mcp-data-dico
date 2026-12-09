using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DataDico.Shared.Mcp;

public static class McpCursor
{
    public const int MaxLength = 1024;
    private const int HashLength = 16;

    public static string HashFilters(string normalizedFilters) =>
        HashFilters([normalizedFilters]);

    public static string HashFilters(IReadOnlyList<string> normalizedFilters)
    {
        ArgumentNullException.ThrowIfNull(normalizedFilters);
        var json = JsonSerializer.SerializeToUtf8Bytes(normalizedFilters, CursorJsonOptions);
        return Convert.ToHexStringLower(SHA256.HashData(json).AsSpan(0, HashLength));
    }

    public static string Encode(
        McpCursorSigner signer,
        string tool,
        string filtersHash,
        IReadOnlyList<string> key,
        int maxLength = MaxLength)
    {
        ArgumentNullException.ThrowIfNull(signer);
        ArgumentNullException.ThrowIfNull(tool);
        ArgumentNullException.ThrowIfNull(filtersHash);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1);

        var payload = JsonSerializer.SerializeToUtf8Bytes(
            new CursorDocument(2, tool, filtersHash, key),
            CursorJsonOptions);
        var cursor = $"{ToBase64Url(payload)}.{ToBase64Url(signer.Sign(payload))}";
        if (cursor.Length > maxLength)
            throw new InvalidOperationException(
                $"Le curseur encode depasse la limite de {maxLength} caracteres.");
        return cursor;
    }

    public static string HashKey(IReadOnlyList<string> key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var json = JsonSerializer.SerializeToUtf8Bytes(key, CursorJsonOptions);
        return Convert.ToHexStringLower(SHA256.HashData(json).AsSpan(0, HashLength));
    }

    public static IReadOnlyList<string> Decode(
        McpCursorSigner signer,
        string cursor,
        string tool,
        string filtersHash,
        int maxLength = MaxLength)
    {
        ArgumentNullException.ThrowIfNull(signer);
        if (string.IsNullOrEmpty(cursor)
            || cursor.Length > maxLength
            || cursor.Count(character => character == '.') != 1)
            throw Invalid();

        try
        {
            var separator = cursor.IndexOf('.');
            var payload = FromBase64Url(cursor[..separator]);
            var signature = FromBase64Url(cursor[(separator + 1)..]);
            if (!signer.Verify(payload, signature))
                throw Invalid();

            var document = JsonSerializer.Deserialize<CursorDocument>(payload, CursorJsonOptions);
            if (document is null
                || document.Version != 2
                || !string.Equals(document.Tool, tool, StringComparison.Ordinal)
                || !string.Equals(document.FiltersHash, filtersHash, StringComparison.Ordinal)
                || document.Key is null
                || document.Key.Count == 0
                || document.Key.Any(string.IsNullOrEmpty))
                throw Invalid();

            return document.Key;
        }
        catch (McpToolException)
        {
            throw;
        }
        catch (Exception ex) when (ex is FormatException
                                   or JsonException
                                   or NotSupportedException
                                   or ArgumentException)
        {
            throw Invalid();
        }
    }

    public static McpToolException Invalid() =>
        new(McpErrorCode.InvalidCursor, "Le curseur est invalide.");

    private static string ToBase64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static byte[] FromBase64Url(string value)
    {
        if (value.Length == 0
            || value.Any(character =>
                character is not (>= 'A' and <= 'Z')
                    and not (>= 'a' and <= 'z')
                    and not (>= '0' and <= '9')
                    and not '-' and not '_'))
            throw new FormatException();
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 += (value.Length % 4) switch
        {
            2 => "==",
            3 => "=",
            0 => "",
            _ => throw new FormatException(),
        };
        var bytes = Convert.FromBase64String(base64);
        if (!string.Equals(ToBase64Url(bytes), value, StringComparison.Ordinal))
            throw new FormatException();
        return bytes;
    }

    private static JsonSerializerOptions CursorJsonOptions { get; } = new(JsonSerializerDefaults.Web);

    private sealed record CursorDocument(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("t")] string Tool,
        [property: JsonPropertyName("f")] string FiltersHash,
        [property: JsonPropertyName("k")] IReadOnlyList<string> Key);
}
