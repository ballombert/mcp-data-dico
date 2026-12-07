using DataDico.Shared.Contract;

namespace DataDico.Shared.Catalog;

public static class CatalogMapping
{
    /// <summary>Partie technique d'un objet catalogue, colonnes actives seulement.</summary>
    public static SnapshotObject ToSnapshotObject(CatalogObject o) => new()
    {
        Schema = o.Schema,
        Name = o.Name,
        Kind = o.Kind,
        Comment = o.NativeComment,
        Columns = o.Columns.Where(c => c.Status == CatalogStatus.Active).OrderBy(c => c.Ordinal).Select(ToSnapshotColumn).ToList(),
        PrimaryKey = SnapshotJson.FromCanonical<SnapshotKey>(o.PrimaryKeyJson),
        UniqueConstraints = SnapshotJson.FromCanonical<List<SnapshotKey>>(o.UniqueConstraintsJson) ?? [],
        ForeignKeys = SnapshotJson.FromCanonical<List<SnapshotForeignKey>>(o.ForeignKeysJson) ?? [],
        Indexes = SnapshotJson.FromCanonical<List<SnapshotIndex>>(o.IndexesJson) ?? [],
    };

    public static SnapshotColumn ToSnapshotColumn(CatalogColumn c) => new()
    {
        Name = c.Name, Ordinal = c.Ordinal, DataType = c.DataType, NativeType = c.NativeType, MaxLength = c.MaxLength,
        Precision = c.Precision, Scale = c.Scale, IsNullable = c.IsNullable, DefaultValue = c.DefaultValue,
        IsIdentity = c.IsIdentity, IsComputed = c.IsComputed, ComputedExpression = c.ComputedExpression, Comment = c.NativeComment,
    };

    public static void CopyTechnical(SnapshotObject from, CatalogObject to)
    {
        to.Kind = from.Kind!;
        to.NativeComment = from.Comment;
        to.PrimaryKeyJson = from.PrimaryKey is null ? null : SnapshotJson.ToCanonical(from.PrimaryKey);
        to.UniqueConstraintsJson = SnapshotJson.ToCanonical(from.UniqueConstraints ?? []);
        to.ForeignKeysJson = SnapshotJson.ToCanonical(from.ForeignKeys ?? []);
        to.IndexesJson = SnapshotJson.ToCanonical(from.Indexes ?? []);
    }

    public static void CopyColumn(SnapshotColumn from, CatalogColumn to)
    {
        to.Name = from.Name!;
        to.Ordinal = from.Ordinal;
        to.DataType = from.DataType!;
        to.NativeType = from.NativeType!;
        to.MaxLength = from.MaxLength;
        to.Precision = from.Precision;
        to.Scale = from.Scale;
        to.IsNullable = from.IsNullable;
        to.DefaultValue = from.DefaultValue;
        to.IsIdentity = from.IsIdentity;
        to.IsComputed = from.IsComputed;
        to.ComputedExpression = from.ComputedExpression;
        to.NativeComment = from.Comment;
    }
}
