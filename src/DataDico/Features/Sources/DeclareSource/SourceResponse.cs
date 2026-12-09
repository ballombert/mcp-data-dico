using DataDico.Shared.Catalog;
using DataDico.Shared.Secrets;

namespace DataDico.Features.Sources.DeclareSource;

public sealed record SourceResponse(
    Guid Id, string Key, string DisplayName, string? Description, string Engine, string? Host, int? Port,
    string? Database, string? Username, string? SecretRef, bool Encrypt, bool TrustServerCertificate,
    string ConnectionStatus, bool SecretAvailable, long Revision, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    DateTimeOffset? LastImportedAt, int ObjectCount, string DescriptionStatus, long AnnotationVersion)
{
    public static SourceResponse From(Source s, int objectCount, ISecretResolver secrets) => new(
        s.Id, s.Key, s.DisplayName, s.Description, s.Engine, s.Host, s.Port, s.Database, s.Username, s.SecretRef,
        s.Encrypt, s.TrustServerCertificate,
        s.IsConfiguredForConnection ? "configured" : "not-configured",
        !string.IsNullOrEmpty(s.SecretRef) && secrets.Resolve(s.SecretRef).Status == SecretLookupStatus.Found,
        s.Revision, s.CreatedAt, s.UpdatedAt, s.LastImportedAt, objectCount, s.DescriptionStatus, s.AnnotationVersion);
}
