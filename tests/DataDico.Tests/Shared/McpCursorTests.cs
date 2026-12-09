using System.Text;
using DataDico.Shared.Catalog;
using DataDico.Shared.Mcp;

namespace DataDico.Tests.Shared;

public class McpCursorTests
{
    private static readonly string FiltersHash = McpCursor.HashFilters(string.Empty);

    [Fact]
    public void Round_trips()
    {
        var key = new[] { "CRM", "3f6c2a9e-6f1b-4a77-9b1e-0c8f0f5d1a20" };
        using var signer = new SignerScope();

        var cursor = McpCursor.Encode(signer.Value, McpToolNames.ListDatasources, FiltersHash, key);

        Assert.Equal(key, McpCursor.Decode(
            signer.Value,
            cursor,
            McpToolNames.ListDatasources,
            FiltersHash));
        Assert.DoesNotContain("=", cursor);
    }

    [Fact]
    public void Invalid_base64_is_rejected()
    {
        using var signer = new SignerScope();
        var ex = Assert.Throws<McpToolException>(() =>
            McpCursor.Decode(signer.Value, "@@@", McpToolNames.ListDatasources, FiltersHash));

        Assert.Equal(McpErrorCode.InvalidCursor, ex.Code);
    }

    [Fact]
    public void Unknown_version_is_rejected()
    {
        using var signer = new SignerScope();
        var cursor = EncodeRaw(
            """{"v":3,"t":"list_datasources","f":"e3b0c44298fc1c14","k":["CRM","key"]}""",
            signer.Value);

        var ex = Assert.Throws<McpToolException>(() =>
            McpCursor.Decode(signer.Value, cursor, McpToolNames.ListDatasources, FiltersHash));

        Assert.Equal(McpErrorCode.InvalidCursor, ex.Code);
    }

    [Fact]
    public void Cursor_longer_than_maximum_is_rejected()
    {
        using var signer = new SignerScope();
        var ex = Assert.Throws<McpToolException>(() =>
            McpCursor.Decode(
                signer.Value,
                new string('a', 1025),
                McpToolNames.ListDatasources,
                FiltersHash));

        Assert.Equal(McpErrorCode.InvalidCursor, ex.Code);
    }

    [Fact]
    public void Different_filters_hash_is_rejected()
    {
        using var signer = new SignerScope();
        var cursor = McpCursor.Encode(
            signer.Value,
            McpToolNames.ListDatasources,
            McpCursor.HashFilters("query=test"),
            ["CRM", "key"]);

        var ex = Assert.Throws<McpToolException>(() =>
            McpCursor.Decode(signer.Value, cursor, McpToolNames.ListDatasources, FiltersHash));

        Assert.Equal(McpErrorCode.InvalidCursor, ex.Code);
    }

    [Fact]
    public void Filter_values_with_delimiters_do_not_collide()
    {
        var first = McpCursor.HashFilters(["x\ns=y", "z"]);
        var second = McpCursor.HashFilters(["x", "y\ns=z"]);

        Assert.NotEqual(first, second);
        Assert.Equal(32, first.Length);
    }

    [Fact]
    public void Encoding_over_the_configured_limit_is_rejected()
    {
        using var signer = new SignerScope();
        Assert.Throws<InvalidOperationException>(() =>
            McpCursor.Encode(
                signer.Value,
                McpToolNames.SearchTables,
                FiltersHash,
                [new string('"', 1024)],
                maxLength: McpCursor.MaxLength));
    }

    [Fact]
    public void Signer_creates_a_private_32_byte_key_and_exposes_no_secret()
    {
        using var signer = new SignerScope();
        var cursor = McpCursor.Encode(
            signer.Value,
            McpToolNames.ListDatasources,
            FiltersHash,
            ["CRM", "key"]);
        var path = Path.Combine(signer.DataDir, ".mcp-cursor.key");
        var key = File.ReadAllBytes(path);

        Assert.Equal(32, key.Length);
        Assert.DoesNotContain(Convert.ToHexString(key), cursor, StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToBase64String(key), cursor, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(
            signer.DataDir,
            ".mcp-cursor-key-*.tmp",
            SearchOption.TopDirectoryOnly));
        if (!OperatingSystem.IsWindows())
        {
            var mode = File.GetUnixFileMode(path);
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite,
                mode);
        }
    }

    [Fact]
    public void Signer_repairs_permissions_on_an_existing_key()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var signer = new SignerScope();
        var first = McpCursor.Encode(
            signer.Value,
            McpToolNames.ListDatasources,
            FiltersHash,
            ["CRM", "key"]);
        var path = Path.Combine(signer.DataDir, ".mcp-cursor.key");
        File.SetUnixFileMode(
            path,
            UnixFileMode.UserRead
            | UnixFileMode.UserWrite
            | UnixFileMode.OtherRead
            | UnixFileMode.OtherWrite);

        var reloaded = new McpCursorSigner(new CatalogDatabase(signer.DataDir));
        Assert.NotNull(McpCursor.Decode(
            reloaded,
            first,
            McpToolNames.ListDatasources,
            FiltersHash));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite,
            File.GetUnixFileMode(path));
    }

    [Fact]
    public void Signer_rejects_a_key_with_an_invalid_length()
    {
        using var signer = new SignerScope();
        var path = Path.Combine(signer.DataDir, ".mcp-cursor.key");
        File.WriteAllBytes(path, new byte[31]);

        var exception = Assert.Throws<InvalidOperationException>(
            () => McpCursor.Encode(
                signer.Value,
                McpToolNames.ListDatasources,
                FiltersHash,
                ["CRM", "key"]));

        Assert.Equal(
            "La cle d'authentification des curseurs est invalide.",
            exception.Message);
    }

    private static string EncodeRaw(string json, McpCursorSigner signer)
    {
        var payload = Encoding.UTF8.GetBytes(json);
        return ToBase64Url(payload) + "." + ToBase64Url(signer.Sign(payload));
    }

    private static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class SignerScope : IDisposable
    {
        public SignerScope()
        {
            DataDir = Directory.CreateTempSubdirectory("datadico-mcp-cursor-").FullName;
            Value = new McpCursorSigner(new CatalogDatabase(DataDir));
        }

        public string DataDir { get; }
        public McpCursorSigner Value { get; }

        public void Dispose() => Directory.Delete(DataDir, true);
    }
}
