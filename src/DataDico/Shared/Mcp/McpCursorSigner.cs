using System.Security.Cryptography;
using DataDico.Shared.Catalog;

namespace DataDico.Shared.Mcp;

public sealed class McpCursorSigner
{
    private const int KeyLength = 32;
    private const string KeyFileName = ".mcp-cursor.key";
    private readonly Lazy<byte[]> _key;

    public McpCursorSigner(CatalogDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _key = new Lazy<byte[]>(() =>
            LoadOrCreateKey(Path.Combine(Path.GetDirectoryName(database.FilePath)!, KeyFileName)),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    internal byte[] Sign(ReadOnlySpan<byte> payload)
    {
        using var hmac = new HMACSHA256(_key.Value);
        return hmac.ComputeHash(payload.ToArray());
    }

    internal bool Verify(ReadOnlySpan<byte> payload, ReadOnlySpan<byte> signature)
    {
        if (signature.Length != SHA256.HashSizeInBytes)
            return false;
        Span<byte> expected = stackalloc byte[SHA256.HashSizeInBytes];
        using var hmac = new HMACSHA256(_key.Value);
        if (!hmac.TryComputeHash(payload, expected, out var written)
            || written != expected.Length)
            return false;
        return CryptographicOperations.FixedTimeEquals(expected, signature);
    }

    private static byte[] LoadOrCreateKey(string path)
    {
        if (File.Exists(path))
            return ReadKey(path);

        var directory = Path.GetDirectoryName(path)!;
        var temporaryPath = Path.Combine(directory, $".mcp-cursor-key-{Guid.NewGuid():N}.tmp");
        var key = RandomNumberGenerator.GetBytes(KeyLength);
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                Options = FileOptions.WriteThrough,
            };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode =
                    UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(temporaryPath, options))
            {
                stream.Write(key);
                stream.Flush(flushToDisk: true);
            }

            try
            {
                File.Move(temporaryPath, path);
            }
            catch (IOException) when (File.Exists(path))
            {
            }

            return ReadKey(path);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static byte[] ReadKey(string path)
    {
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite);
        var key = File.ReadAllBytes(path);
        if (key.Length != KeyLength)
            throw new InvalidOperationException("La cle d'authentification des curseurs est invalide.");
        return key;
    }
}
