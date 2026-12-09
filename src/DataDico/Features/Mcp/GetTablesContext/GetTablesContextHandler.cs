using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;
using DataDico.Shared.Mcp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Linq.Expressions;

namespace DataDico.Features.Mcp.GetTablesContext;

public sealed class GetTablesContextHandler(
    CatalogDbContext db,
    IOptions<McpLimitsOptions> options,
    ContextSizeBudget budget)
{
    private readonly McpLimitsOptions _limits = options.Value;

    public async Task<GetTablesContextResult> GetAsync(
        string? datasource,
        string[]? tables,
        bool includeIndexes,
        CancellationToken ct)
    {
        Validate(datasource, tables);
        var requested = new List<string>();
        var requestedSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var table in tables!)
            if (requestedSet.Add(table))
                requested.Add(table);
        if (requested.Count > _limits.ContextMaxObjects)
            throw new McpToolException(
                McpErrorCode.RequestTooLarge,
                "Le nombre d'objets demandes depasse la limite.",
                new[]
                {
                    new
                    {
                        path = "tables",
                        code = "too-many",
                        message = $"Un appel accepte au plus {_limits.ContextMaxObjects} objets.",
                        max = _limits.ContextMaxObjects,
                    },
                });

        await using var transaction = await CatalogTransactions.BeginReadAsync(db, ct);
        var source = await db.Sources.AsNoTracking()
            .Where(item => item.Key == datasource)
            .Select(item => new { item.Id, item.Key, item.DisplayName })
            .SingleOrDefaultAsync(ct);
        if (source is null)
            throw new McpToolException(
                McpErrorCode.DatasourceNotFound,
                "La source demandee est inconnue.");

        var parsed = requested.Select(value =>
            QualifiedName.TryParse(value, out var schema, out var name)
                ? new RequestedTable(value, schema, name, true)
                : new RequestedTable(value, "", "", false))
            .ToList();
        var validRequests = parsed.Where(item => item.Valid).ToList();
        var objectRows = await db.CatalogObjects.AsNoTracking()
            .Where(ForNames(source.Id, validRequests.Select(item => (item.Schema, item.Name)).ToList()))
            .ToListAsync(ct);

        var visibleRequested = new List<CatalogObject>();
        var unavailable = new List<UnavailableTableContext>();
        foreach (var item in parsed)
        {
            if (!item.Valid)
            {
                unavailable.Add(new UnavailableTableContext(
                    item.Original,
                    "invalid-name",
                    "Nom qualifie attendu : schema.nom.",
                    null));
                continue;
            }

            var exact = objectRows.FirstOrDefault(value =>
                value.Schema == item.Schema && value.Name == item.Name);
            if (exact is null)
            {
                var suggestion = await FindSuggestionAsync(
                    source.Id, item.Schema, item.Name, ct);
                unavailable.Add(new UnavailableTableContext(
                    item.Original,
                    "not-found",
                    "Objet inconnu dans cette source.",
                    suggestion));
                continue;
            }
            if (exact.Status == CatalogStatus.Retired)
            {
                unavailable.Add(new UnavailableTableContext(
                    item.Original,
                    "retired",
                    "Objet retire du catalogue : aucun contexte fourni.",
                    null));
                continue;
            }
            if (exact.IsIgnored)
            {
                unavailable.Add(new UnavailableTableContext(
                    item.Original,
                    "ignored",
                    "Objet ignore du catalogue : aucun contexte fourni.",
                    null));
                continue;
            }
            visibleRequested.Add(exact);
        }

        var candidates = await AssembleAsync(
            source.Id,
            visibleRequested,
            includeIndexes,
            ct);
        var fitted = budget.Fit(
            source.Key,
            source.DisplayName,
            requested.Count,
            candidates,
            unavailable,
            _limits,
            requested);
        await transaction.CommitAsync(ct);
        return new GetTablesContextResult(
            source.Key,
            source.DisplayName,
            requested.Count,
            fitted.Objects,
            fitted.Unavailable,
            fitted.NotReturned,
            fitted.Truncated
            || fitted.NotReturned.Count > 0
            || fitted.Objects.Any(item =>
                item.ColumnsTruncated
                || item.Columns.Any(column => column.EnumValuesTruncated)
                || item.ReferencedByTruncated
                || item.BusinessRelationsTruncated),
            ContextSizeBudget.ContextLimits(_limits));
    }

    private async Task<IReadOnlyList<TableContext>> AssembleAsync(
        Guid sourceId,
        IReadOnlyList<CatalogObject> requested,
        bool includeIndexes,
        CancellationToken ct)
    {
        var requestedIds = requested.Select(item => item.Id).ToList();
        if (requested.Count == 0)
            return [];

        var columnsByObject = new Dictionary<long, List<CatalogColumn>>();
        var columnCounts = new Dictionary<long, int>();
        foreach (var requestedId in requestedIds)
        {
            var columns = db.CatalogColumns.AsNoTracking()
                .Where(item => item.ObjectId == requestedId && item.Status == CatalogStatus.Active);
            columnCounts[requestedId] = await columns.CountAsync(ct);
            columnsByObject[requestedId] = await columns
                .OrderBy(item => item.Ordinal)
                .Take(_limits.ContextMaxColumnsPerObject)
                .ToListAsync(ct);
        }

        var outgoingTargets = requested
            .SelectMany(item =>
                SnapshotJson.FromCanonical<List<SnapshotForeignKey>>(item.ForeignKeysJson) ?? [])
            .Where(item => item.ReferencedSchema is not null && item.ReferencedObject is not null)
            .Select(item => (item.ReferencedSchema!, item.ReferencedObject!))
            .Distinct()
            .ToList();
        var targetObjects = await db.CatalogObjects.AsNoTracking()
            .Where(ForNames(sourceId, outgoingTargets))
            .Select(item => new
            {
                item.Schema,
                item.Name,
                item.Status,
                item.IsIgnored,
            })
            .ToListAsync(ct);
        var objectsByName = targetObjects.ToDictionary(
            item => (item.Schema, item.Name),
            item => new RelatedTarget(item.Status, item.IsIgnored));
        var incoming = await IncomingForeignKeys.ForObjectsAsync(db, sourceId, requestedIds, ct);

        var relationRows = await db.BusinessRelations.AsNoTracking()
            .Include(item => item.ColumnPairs)
            .Where(item => requestedIds.Contains(item.FromObjectId) || requestedIds.Contains(item.ToObjectId))
            .ToListAsync(ct);
        var relationObjectIds = relationRows
            .SelectMany(item => new[] { item.FromObjectId, item.ToObjectId })
            .Distinct()
            .ToList();
        var relationObjects = await db.CatalogObjects.AsNoTracking()
            .Where(item => relationObjectIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, ct);
        var relationColumnIds = relationRows
            .SelectMany(item => item.ColumnPairs.SelectMany(pair => new[] { pair.FromColumnId, pair.ToColumnId }))
            .Distinct()
            .ToList();
        var relationColumns = await db.CatalogColumns.AsNoTracking()
            .Where(item => relationColumnIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, ct);

        var result = new List<TableContext>(requested.Count);
        foreach (var current in requested)
        {
            var activeColumns = columnsByObject.GetValueOrDefault(current.Id, []);
            var columns = activeColumns
                .Take(_limits.ContextMaxColumnsPerObject)
                .Select(ToColumn)
                .ToList();
            var outgoing = SnapshotJson.FromCanonical<List<SnapshotForeignKey>>(current.ForeignKeysJson) ?? [];
            var foreignKeys = outgoing.Select(item =>
            {
                var relatedName = QualifiedName.Format(
                    item.ReferencedSchema ?? "",
                    item.ReferencedObject ?? "");
                var (available, reason) = RelatedAvailability(
                    objectsByName, item.ReferencedSchema ?? "", item.ReferencedObject ?? "");
                return new TableContextForeignKey(
                    item.Name,
                    item.Columns ?? [],
                    relatedName,
                    item.ReferencedColumns ?? [],
                    available,
                    reason,
                    item.OnDelete,
                    item.OnUpdate);
            }).ToList();

            var currentIncoming = incoming
                .Where(item => item.TargetObjectId == current.Id)
                .OrderBy(item => item.FromSchema, StringComparer.Ordinal)
                .ThenBy(item => item.FromName, StringComparer.Ordinal)
                .ThenBy(item => item.Name, StringComparer.Ordinal)
                .ToList();
            var referencedBy = currentIncoming
                .Take(_limits.ContextMaxIncomingPerObject)
                .Select(item => new TableContextIncomingForeignKey(
                    QualifiedName.Format(item.FromSchema, item.FromName),
                    item.Name,
                    item.Columns,
                    item.RelatedColumns))
                .ToList();

            var omittedOrphaned = 0;
            var omittedUnavailable = 0;
            var exposedRelations = new List<TableContextBusinessRelation>();
            var exposedIncoming = 0;
            var incomingTruncated = false;
            foreach (var relation in relationRows.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                if (relation.FromObjectId != current.Id && relation.ToObjectId != current.Id)
                    continue;
                if (relation.Status == RelationStatus.Orphaned)
                {
                    omittedOrphaned++;
                    continue;
                }
                if (relation.Status != RelationStatus.Valid)
                {
                    omittedUnavailable++;
                    continue;
                }

                var otherId = relation.FromObjectId == current.Id
                    ? relation.ToObjectId
                    : relation.FromObjectId;
                if (!relationObjects.TryGetValue(relation.FromObjectId, out var fromObject)
                    || !relationObjects.TryGetValue(relation.ToObjectId, out var toObject)
                    || !IsVisible(fromObject) || !IsVisible(toObject)
                    || relation.ColumnPairs.Any(pair =>
                        !relationColumns.TryGetValue(pair.FromColumnId, out var fromColumn)
                        || !relationColumns.TryGetValue(pair.ToColumnId, out var toColumn)
                        || fromColumn.Status != CatalogStatus.Active
                        || toColumn.Status != CatalogStatus.Active
                        || fromColumn.ObjectId != relation.FromObjectId
                        || toColumn.ObjectId != relation.ToObjectId))
                {
                    omittedUnavailable++;
                    continue;
                }

                var direction = relation.FromObjectId == relation.ToObjectId
                    ? "self"
                    : relation.FromObjectId == current.Id ? "outgoing" : "incoming";
                if (direction == "incoming")
                {
                    exposedIncoming++;
                    if (exposedIncoming > _limits.ContextMaxIncomingPerObject)
                    {
                        incomingTruncated = true;
                        continue;
                    }
                }
                var other = relationObjects[otherId];
                var pairs = relation.ColumnPairs.OrderBy(pair => pair.Ordinal)
                    .Select(pair =>
                    {
                        var from = relationColumns[pair.FromColumnId].Name;
                        var to = relationColumns[pair.ToColumnId].Name;
                        return direction == "incoming"
                            ? new TableContextColumnPair(to, from)
                            : new TableContextColumnPair(from, to);
                    })
                    .ToList();
                exposedRelations.Add(new TableContextBusinessRelation(
                    relation.Key,
                    relation.Name,
                    direction,
                    QualifiedName.Format(other.Schema, other.Name),
                    pairs,
                    relation.Description));
            }

            var primaryKey = SnapshotJson.FromCanonical<SnapshotKey>(current.PrimaryKeyJson);
            var unique = SnapshotJson.FromCanonical<List<SnapshotKey>>(current.UniqueConstraintsJson) ?? [];
            var indexes = includeIndexes
                ? SnapshotJson.FromCanonical<List<SnapshotIndex>>(current.IndexesJson) ?? []
                : null;
            result.Add(new TableContext(
                QualifiedName.Format(current.Schema, current.Name),
                current.Schema,
                current.Name,
                current.Kind,
                Documented(current.Description, current.DescriptionStatus),
                current.NativeComment,
                current.Domain,
                columnCounts.GetValueOrDefault(current.Id),
                columns.Count < columnCounts.GetValueOrDefault(current.Id),
                columns,
                ToKey(primaryKey),
                unique.Select(item => ToKey(item)!).ToList(),
                foreignKeys,
                referencedBy,
                currentIncoming.Count > referencedBy.Count,
                exposedRelations,
                incomingTruncated,
                new TableContextOmittedRelations(omittedOrphaned, omittedUnavailable),
                indexes));
        }
        return result;
    }

    private TableContextColumn ToColumn(CatalogColumn column)
    {
        var enumValues = column.EnumValues;
        var retained = enumValues.Take(_limits.ContextMaxEnumValuesPerColumn).ToList();
        return new TableContextColumn(
            column.Name,
            column.Ordinal,
            column.DataType,
            column.NativeType,
            column.MaxLength,
            column.Precision,
            column.Scale,
            column.IsNullable,
            column.DefaultValue,
            column.IsIdentity,
            column.IsComputed,
            Documented(column.Description, column.DescriptionStatus),
            column.NativeComment,
            column.IsSensitive,
            retained,
            enumValues.Count > retained.Count);
    }

    private static TableContextKey? ToKey(SnapshotKey? key) =>
        key is null ? null : new TableContextKey(key.Name, key.Columns ?? []);

    private static bool IsVisible(CatalogObject item) =>
        item.Status == CatalogStatus.Active && !item.IsIgnored;

    private static string? Documented(string? value, string status) =>
        status == DescriptionStatus.Documented ? value : null;

    private static (bool Available, string? Reason) RelatedAvailability(
        IReadOnlyDictionary<(string Schema, string Name), RelatedTarget> objects,
        string schema,
        string name)
    {
        if (!objects.TryGetValue((schema, name), out var item))
            return (false, "not-in-catalog");
        if (item.Status == CatalogStatus.Retired)
            return (false, "retired");
        if (item.IsIgnored)
            return (false, "ignored");
        return (true, null);
    }

    private async Task<string?> FindSuggestionAsync(
        Guid sourceId,
        string schema,
        string name,
        CancellationToken ct)
    {
        var lowerSchema = AsciiLower(schema);
        var lowerName = AsciiLower(name);
        var match = await db.CatalogObjects.AsNoTracking()
            .Where(item => item.SourceId == sourceId)
            .VisibleObjects()
            .Where(item => item.Schema.ToLower() == lowerSchema && item.Name.ToLower() == lowerName)
            .OrderBy(item => item.Schema).ThenBy(item => item.Name)
            .Take(1)
            .Select(item => new { item.Schema, item.Name })
            .SingleOrDefaultAsync(ct);
        return match is null ? null : QualifiedName.Format(match.Schema, match.Name);
    }

    private static string AsciiLower(string value)
    {
        return string.Concat(value.Select(character =>
            character is >= 'A' and <= 'Z' ? (char)(character + 32) : character));
    }

    private static Expression<Func<CatalogObject, bool>> ForNames(
        Guid sourceId,
        IReadOnlyCollection<(string Schema, string Name)> names)
    {
        var item = Expression.Parameter(typeof(CatalogObject), "item");
        Expression body = Expression.Constant(false);
        foreach (var name in names)
        {
            var schema = Expression.Call(
                typeof(string).GetMethod(nameof(string.Equals), [typeof(string), typeof(string)])!,
                Expression.Property(item, nameof(CatalogObject.Schema)),
                Expression.Constant(name.Schema));
            var objectName = Expression.Call(
                typeof(string).GetMethod(nameof(string.Equals), [typeof(string), typeof(string)])!,
                Expression.Property(item, nameof(CatalogObject.Name)),
                Expression.Constant(name.Name));
            body = Expression.OrElse(body, Expression.AndAlso(schema, objectName));
        }
        body = Expression.AndAlso(
            Expression.Equal(
                Expression.Property(item, nameof(CatalogObject.SourceId)),
                Expression.Constant(sourceId)),
            body);
        return Expression.Lambda<Func<CatalogObject, bool>>(body, item);
    }

    private void Validate(string? datasource, string[]? tables)
    {
        var details = new List<object>();
        if (string.IsNullOrWhiteSpace(datasource))
            details.Add(new { path = "datasource", code = "required", message = "La source est requise." });
        if (tables is null)
            details.Add(new { path = "tables", code = "required", message = "La liste des objets est requise." });
        else if (tables.Length == 0)
            details.Add(new { path = "tables", code = "out-of-range", message = "La liste des objets ne peut pas etre vide." });
        else
            foreach (var (table, index) in tables.Select((table, index) => (table, index)))
                if (string.IsNullOrWhiteSpace(table))
                    details.Add(new
                    {
                        path = $"tables[{index}]",
                        code = "required",
                        message = "Le nom d'objet ne peut pas etre vide.",
                    });
        if (details.Count > 0)
            throw new McpToolException(
                McpErrorCode.InvalidArgument,
                "Des arguments de l'outil sont invalides.",
                details);
    }

    private sealed record RequestedTable(string Original, string Schema, string Name, bool Valid);
    private sealed record RelatedTarget(string Status, bool IsIgnored);
}
