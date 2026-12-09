using DataDico.Shared.Catalog.Annotations;

namespace DataDico.Shared.Catalog;

public sealed class Source
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = Guid.NewGuid().ToString("N");
    public string DisplayName { get; set; } = "";
    public string? Description { get; set; }
    public string DescriptionStatus { get; set; } = Annotations.DescriptionStatus.Undocumented;
    public long AnnotationVersion { get; set; } = 1;
    public DateTimeOffset? AnnotatedAt { get; set; }
    public string Engine { get; set; } = "";
    public string? Host { get; set; }
    public int? Port { get; set; }
    public string? Database { get; set; }
    public string? Username { get; set; }
    public string? SecretRef { get; set; }
    public bool Encrypt { get; set; } = true;
    public bool TrustServerCertificate { get; set; }
    public long Revision { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? LastImportedAt { get; set; }
    public List<SourceAlias> Aliases { get; set; } = [];

    public bool IsConfiguredForConnection => !string.IsNullOrEmpty(Host) && !string.IsNullOrEmpty(Username)
        && !string.IsNullOrEmpty(SecretRef);
}

public sealed class SourceAlias
{
    public long Id { get; set; }
    public Guid SourceId { get; set; }
    public string ExternalKey { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public static class CatalogStatus
{
    public const string Active = "active";
    public const string Retired = "retired";
}

public sealed class CatalogObject
{
    public long Id { get; set; }
    public Guid SourceId { get; set; }
    public Source? Source { get; set; }
    public string Schema { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public string? NativeComment { get; set; }
    public string? Description { get; set; }
    public string DescriptionStatus { get; set; } = Annotations.DescriptionStatus.Undocumented;
    public string? Domain { get; set; }
    public bool IsIgnored { get; set; }
    public long AnnotationVersion { get; set; } = 1;
    public DateTimeOffset? AnnotatedAt { get; set; }
    public string Status { get; set; } = CatalogStatus.Active;
    public DateTimeOffset? RetiredAt { get; set; }
    public string? PrimaryKeyJson { get; set; }
    public string UniqueConstraintsJson { get; set; } = "[]";
    public string ForeignKeysJson { get; set; } = "[]";
    public string IndexesJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<CatalogColumn> Columns { get; set; } = [];
}

public sealed class CatalogDomain
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Icon { get; set; } = "mdi-folder-outline";
    public string Color { get; set; } = "#226B66";
    public Guid? ParentId { get; set; }
    public CatalogDomain? Parent { get; set; }
    public List<CatalogDomain> Children { get; set; } = [];
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CatalogObjectDomain
{
    public long ObjectId { get; set; }
    public CatalogObject? Object { get; set; }
    public Guid DomainId { get; set; }
    public CatalogDomain? Domain { get; set; }
    public long CreatedAtTicks { get; set; }
}

public sealed class CatalogColumn
{
    public long Id { get; set; }
    public long ObjectId { get; set; }
    public string Name { get; set; } = "";
    public int Ordinal { get; set; }
    public string DataType { get; set; } = "";
    public string NativeType { get; set; } = "";
    public long? MaxLength { get; set; }
    public int? Precision { get; set; }
    public int? Scale { get; set; }
    public bool IsNullable { get; set; }
    public string? DefaultValue { get; set; }
    public bool IsIdentity { get; set; }
    public bool IsComputed { get; set; }
    public string? ComputedExpression { get; set; }
    public string? NativeComment { get; set; }
    public string? Description { get; set; }
    public string DescriptionStatus { get; set; } = Annotations.DescriptionStatus.Undocumented;
    public bool IsSensitive { get; set; }
    public string EnumValuesJson { get; set; } = "[]";
    public long AnnotationVersion { get; set; } = 1;
    public DateTimeOffset? AnnotatedAt { get; set; }
    public string Status { get; set; } = CatalogStatus.Active;
    public DateTimeOffset? RetiredAt { get; set; }

    public List<EnumValue> EnumValues
    {
        get => DataDico.Shared.Contract.SnapshotJson.FromCanonical<List<EnumValue>>(EnumValuesJson) ?? [];
        set => EnumValuesJson = DataDico.Shared.Contract.SnapshotJson.ToCanonical(value);
    }
}
