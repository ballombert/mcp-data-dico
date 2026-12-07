using System.Text.Json;
using System.Text.RegularExpressions;

namespace DataDico.Shared.Secrets;

public enum SecretLookupStatus { Found, Missing, InvalidStore }

public sealed record SecretLookup(SecretLookupStatus Status, string? Value);

public interface ISecretResolver
{
    SecretLookup Resolve(string secretRef);
}

public sealed partial class SecretResolver(string dataDir, Func<string, string?>? getEnv = null) : ISecretResolver
{
    private readonly Func<string, string?> _getEnv = getEnv ?? Environment.GetEnvironmentVariable;

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$")]
    private static partial Regex RefPattern();

    public static bool IsValidRef(string? secretRef) => secretRef is not null && RefPattern().IsMatch(secretRef);

    public static string EnvironmentVariableName(string secretRef) =>
        "DATADICO_SECRET_" + secretRef.ToUpperInvariant().Replace('-', '_').Replace('.', '_');

    public SecretLookup Resolve(string secretRef)
    {
        if (!IsValidRef(secretRef)) return new(SecretLookupStatus.Missing, null);
        var env = _getEnv(EnvironmentVariableName(secretRef));
        if (!string.IsNullOrEmpty(env)) return new(SecretLookupStatus.Found, env);

        var file = Path.Combine(dataDir, "secrets.json");
        if (!File.Exists(file)) return new(SecretLookupStatus.Missing, null);
        if (!OperatingSystem.IsWindows())
        {
            var mode = File.GetUnixFileMode(file);
            if ((mode & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.OtherRead | UnixFileMode.OtherWrite)) != 0)
                return new(SecretLookupStatus.InvalidStore, null);
        }
        try
        {
            using var stream = File.OpenRead(file);
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
            return map is not null && map.TryGetValue(secretRef, out var v) && !string.IsNullOrEmpty(v)
                ? new(SecretLookupStatus.Found, v)
                : new(SecretLookupStatus.Missing, null);
        }
        catch (JsonException)
        {
            return new(SecretLookupStatus.InvalidStore, null);
        }
    }
}
