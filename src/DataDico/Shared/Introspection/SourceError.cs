using System.Net.Sockets;
using Microsoft.Data.SqlClient;
using MySqlConnector;

namespace DataDico.Shared.Introspection;

public static class SourceErrorCategories
{
    public const string NotConfigured = "not-configured";
    public const string SecretMissing = "secret-missing";
    public const string Unreachable = "unreachable";
    public const string AuthenticationFailed = "authentication-failed";
    public const string DatabaseUnavailable = "database-unavailable";
    public const string InsufficientPermissions = "insufficient-permissions";
    public const string SchemaInaccessible = "schema-inaccessible";
    public const string Timeout = "timeout";
    public const string Cancelled = "cancelled";
    public const string Unexpected = "unexpected";
}

public sealed class SourceException(string category, int? providerErrorCode = null, Exception? inner = null)
    : Exception(SourceErrors.MessageFor(category), inner)
{
    public string Category { get; } = category;
    public int? ProviderErrorCode { get; } = providerErrorCode;
}

public static class SourceErrors
{
    private static readonly Dictionary<string, string> Messages = new()
    {
        [SourceErrorCategories.NotConfigured] = "La connexion de la source n'est pas configuree.",
        [SourceErrorCategories.SecretMissing] = "Le secret reference est introuvable.",
        [SourceErrorCategories.Unreachable] = "Serveur injoignable.",
        [SourceErrorCategories.AuthenticationFailed] = "Authentification refusee par le serveur.",
        [SourceErrorCategories.DatabaseUnavailable] = "Base de donnees indisponible ou inexistante.",
        [SourceErrorCategories.InsufficientPermissions] = "Droits insuffisants pour lire les metadonnees.",
        [SourceErrorCategories.SchemaInaccessible] = "Un schema demande n'est pas visible avec ce compte.",
        [SourceErrorCategories.Timeout] = "Delai depasse.",
        [SourceErrorCategories.Cancelled] = "Operation annulee.",
        [SourceErrorCategories.Unexpected] = "Erreur inattendue lors de l'acces a la source.",
    };

    public static string MessageFor(string category) =>
        Messages.TryGetValue(category, out var m) ? m : Messages[SourceErrorCategories.Unexpected];

    public static string CategorizeMySql(int number) => number switch
    {
        1045 => SourceErrorCategories.AuthenticationFailed,
        1042 => SourceErrorCategories.Unreachable,
        1044 or 1142 or 1143 or 1227 => SourceErrorCategories.InsufficientPermissions,
        1049 => SourceErrorCategories.DatabaseUnavailable,
        _ => SourceErrorCategories.Unexpected,
    };

    public static string CategorizeSqlServer(int number) => number switch
    {
        18456 => SourceErrorCategories.AuthenticationFailed,
        4060 => SourceErrorCategories.DatabaseUnavailable,
        -2 => SourceErrorCategories.Timeout,
        2 or 53 or 40 or 10060 or 10061 or 11001 => SourceErrorCategories.Unreachable,
        229 or 230 or 262 or 297 or 300 => SourceErrorCategories.InsufficientPermissions,
        _ => SourceErrorCategories.Unexpected,
    };

    /// <summary>Traduit une exception de pilote en categorie ; le message du pilote n'est jamais conserve.</summary>
    public static SourceException Translate(Exception ex, CancellationToken ct)
    {
        switch (ex)
        {
            case SourceException se:
                return se;
            case OperationCanceledException when ct.IsCancellationRequested:
                throw ex;
            case MySqlException my:
                if (my.ErrorCode == MySqlErrorCode.CommandTimeoutExpired || my.InnerException is TimeoutException)
                    return new(SourceErrorCategories.Timeout, my.Number);
                if (my.ErrorCode == MySqlErrorCode.QueryInterrupted && ct.IsCancellationRequested)
                    throw new OperationCanceledException(ct);
                if (my.InnerException is SocketException || my.ErrorCode == MySqlErrorCode.UnableToConnectToHost)
                    return new(SourceErrorCategories.Unreachable, my.Number == 0 ? 1042 : my.Number);
                return new(CategorizeMySql(my.Number), my.Number);
            case SqlException sql:
                if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                // Hors Windows, un refus TCP remonte sans numero mais avec une severite de transport (20).
                if (sql.Number == 0 && sql.Class >= 20)
                    return new(SourceErrorCategories.Unreachable, 10061);
                return new(CategorizeSqlServer(sql.Number), sql.Number);
            case TimeoutException:
                return new(SourceErrorCategories.Timeout);
            case SocketException so:
                return new(SourceErrorCategories.Unreachable, so.ErrorCode);
            case InvalidOperationException when ex.InnerException is not null:
                return Translate(ex.InnerException, ct);
            default:
                return new(SourceErrorCategories.Unexpected);
        }
    }
}
