using System.Text.Json.Serialization;
using DataDico.Shared.Contract;
using DataDico.Shared.Catalog.Annotations;

namespace DataDico.Features.Mcp.GetTablesContext;

public sealed record GetTablesContextResult(
    string Datasource,
    string DatasourceName,
    int Requested,
    IReadOnlyList<TableContext> Objects,
    IReadOnlyList<UnavailableTableContext> Unavailable,
    IReadOnlyList<NotReturnedTableContext> NotReturned,
    bool Truncated,
    GetTablesContextLimits Limits);

public sealed record TableContext(
    string QualifiedName,
    string Schema,
    string Name,
    string Kind,
    string? Description,
    string? NativeComment,
    string? Domain,
    int ColumnCount,
    bool ColumnsTruncated,
    IReadOnlyList<TableContextColumn> Columns,
    TableContextKey? PrimaryKey,
    IReadOnlyList<TableContextKey> UniqueConstraints,
    IReadOnlyList<TableContextForeignKey> ForeignKeys,
    IReadOnlyList<TableContextIncomingForeignKey> ReferencedBy,
    bool ReferencedByTruncated,
    IReadOnlyList<TableContextBusinessRelation> BusinessRelations,
    bool BusinessRelationsTruncated,
    TableContextOmittedRelations OmittedRelations,
    IReadOnlyList<SnapshotIndex>? Indexes);

public sealed record TableContextColumn(
    string Name,
    int Ordinal,
    string DataType,
    string NativeType,
    long? MaxLength,
    int? Precision,
    int? Scale,
    bool IsNullable,
    string? DefaultValue,
    bool IsIdentity,
    bool IsComputed,
    string? Description,
    string? NativeComment,
    bool IsSensitive,
    IReadOnlyList<EnumValue> EnumValues,
    bool EnumValuesTruncated);

public sealed record TableContextKey(string? Name, IReadOnlyList<string> Columns);

public sealed record TableContextForeignKey(
    string? Name,
    IReadOnlyList<string> Columns,
    string RelatedObject,
    IReadOnlyList<string> RelatedColumns,
    bool RelatedAvailable,
    string? RelatedUnavailableReason,
    string? OnDelete,
    string? OnUpdate);

public sealed record TableContextIncomingForeignKey(
    string FromObject,
    string? Name,
    IReadOnlyList<string> Columns,
    IReadOnlyList<string> RelatedColumns);

public sealed record TableContextBusinessRelation(
    string Key,
    string? Name,
    string Direction,
    string RelatedObject,
    IReadOnlyList<TableContextColumnPair> ColumnPairs,
    string Description);

public sealed record TableContextColumnPair(string Column, string RelatedColumn);
public sealed record TableContextOmittedRelations(int Orphaned, int RelatedObjectUnavailable);
public sealed record UnavailableTableContext(
    string Requested,
    string Reason,
    string Message,
    string? Suggestion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? IdentifierEncoding = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? RequestIndex = null);

public sealed record NotReturnedTableContext(
    string QualifiedName,
    string Reason,
    int EstimatedBytes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? IdentifierEncoding = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? RequestIndex = null);

public sealed record GetTablesContextLimits(
    int MaxObjects,
    int MaxColumnsPerObject,
    int MaxEnumValuesPerColumn,
    int MaxIncomingPerObject,
    int MaxResponseBytes);
