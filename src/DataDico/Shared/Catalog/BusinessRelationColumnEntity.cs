namespace DataDico.Shared.Catalog;

public sealed class BusinessRelationColumnEntity
{
    public Guid RelationId { get; set; }
    public int Ordinal { get; set; }
    public long FromColumnId { get; set; }
    public long ToColumnId { get; set; }
}
