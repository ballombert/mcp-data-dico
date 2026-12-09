using System.Text.Json.Serialization;

namespace DataDico.Shared.Contract;

public sealed class SnapshotDocument
{
    public const string CurrentFormatVersion = "1.0";
    public const string TechnicalSnapshotKind = "technical-snapshot";
    public const string EnrichedDictionaryKind = "enriched-dictionary";

    public string? FormatVersion { get; set; }
    public string? Kind { get; set; }
    public GeneratorInfo? Generator { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ExportedAt { get; set; }
    public DateTimeOffset? ExtractedAt { get; set; }
    public SnapshotSource? Source { get; set; }
    public SnapshotScope? Scope { get; set; }
    public List<SnapshotObject>? Objects { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<DictionaryRelation>? Relations { get; set; }
}

public sealed class GeneratorInfo
{
    public string? Name { get; set; }
    public string? Version { get; set; }
}

public sealed class SnapshotSource
{
    public string? Key { get; set; }
    public string? DisplayName { get; set; }
    public string? Engine { get; set; }
    public string? Database { get; set; }
    public string? ServerVersion { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SourceAnnotation? Annotation { get; set; }
}

public sealed class SnapshotScope
{
    public List<string>? Schemas { get; set; }
    public bool Complete { get; set; }
    public List<string>? Warnings { get; set; }
}

public sealed class SnapshotObject
{
    public string? Schema { get; set; }
    public string? Name { get; set; }
    public string? Kind { get; set; }
    public string? Comment { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Status { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObjectAnnotation? Annotation { get; set; }
    public List<SnapshotColumn>? Columns { get; set; }
    public SnapshotKey? PrimaryKey { get; set; }
    public List<SnapshotKey>? UniqueConstraints { get; set; }
    public List<SnapshotForeignKey>? ForeignKeys { get; set; }
    public List<SnapshotIndex>? Indexes { get; set; }
}

public sealed class SnapshotColumn
{
    public string? Name { get; set; }
    public int Ordinal { get; set; }
    public string? DataType { get; set; }
    public string? NativeType { get; set; }
    public long? MaxLength { get; set; }
    public int? Precision { get; set; }
    public int? Scale { get; set; }
    public bool IsNullable { get; set; }
    public string? DefaultValue { get; set; }
    public bool IsIdentity { get; set; }
    public bool IsComputed { get; set; }
    public string? ComputedExpression { get; set; }
    public string? Comment { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Status { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ColumnAnnotation? Annotation { get; set; }
}

public sealed class SnapshotKey
{
    public string? Name { get; set; }
    public List<string>? Columns { get; set; }
}

public sealed class SnapshotForeignKey
{
    public string? Name { get; set; }
    public List<string>? Columns { get; set; }
    public string? ReferencedSchema { get; set; }
    public string? ReferencedObject { get; set; }
    public List<string>? ReferencedColumns { get; set; }
    public string? OnDelete { get; set; }
    public string? OnUpdate { get; set; }
}

public sealed class SnapshotIndex
{
    public string? Name { get; set; }
    public bool IsUnique { get; set; }
    public bool IsPrimaryKey { get; set; }
    public string? Type { get; set; }
    public string? Filter { get; set; }
    public List<SnapshotIndexColumn>? Columns { get; set; }
}

public sealed class SnapshotIndexColumn
{
    public string? Name { get; set; }
    public string? Expression { get; set; }
    public bool IsDescending { get; set; }
    public bool IsIncluded { get; set; }
}

public static class ObjectKinds
{
    public const string Table = "table";
    public const string View = "view";
    public static bool IsValid(string? kind) => kind is Table or View;
}

public static class Engines
{
    public const string MySql = "mysql";
    public const string SqlServer = "sqlserver";
    public static bool IsValid(string? engine) => engine is MySql or SqlServer;
}
