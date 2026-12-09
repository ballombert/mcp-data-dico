using DataDico.Shared.Catalog;

namespace DataDico.Shared.Mcp;

public static class CatalogVisibility
{
    public static IQueryable<CatalogObject> VisibleObjects(
        this IQueryable<CatalogObject> query) =>
        query.Where(item => item.Status == CatalogStatus.Active && !item.IsIgnored);

    public static IQueryable<CatalogColumn> VisibleColumns(
        this IQueryable<CatalogColumn> columns,
        IQueryable<CatalogObject> objects) =>
        columns.Where(column =>
            column.Status == CatalogStatus.Active
            && objects.VisibleObjects().Any(item => item.Id == column.ObjectId));

    public static IQueryable<BusinessRelationEntity> ValidBusinessRelations(
        this IQueryable<BusinessRelationEntity> relations) =>
        relations.Where(item => item.Status == RelationStatus.Valid);
}
