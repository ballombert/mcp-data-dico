using DataDico.Shared.Catalog;
using DataDico.Shared.Secrets;

namespace DataDico.Shared.Introspection;

public sealed class ConnectionSettingsFactory(ISecretResolver secrets, ILogger<ConnectionSettingsFactory> logger)
{
    /// <summary>Construit les parametres en memoire ; leve <see cref="SourceException"/> si la source n'est pas utilisable.</summary>
    public ConnectionSettings Create(Source source)
    {
        if (!source.IsConfiguredForConnection)
            throw new SourceException(SourceErrorCategories.NotConfigured);
        var lookup = secrets.Resolve(source.SecretRef!);
        if (lookup.Status == SecretLookupStatus.InvalidStore)
            logger.LogWarning("Fichier secrets.json ignore : droits trop ouverts ou format invalide.");
        if (lookup.Status != SecretLookupStatus.Found)
            throw new SourceException(SourceErrorCategories.SecretMissing);
        return new ConnectionSettings(source.Engine, source.Host!, source.Port, source.Database, source.Username!,
            lookup.Value!, source.Encrypt, source.TrustServerCertificate);
    }
}
