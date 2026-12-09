using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Mcp;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DataDico.Features.Mcp.ListDatasources;

public sealed class ListDatasourcesHandler(
    CatalogDbContext db,
    IOptions<McpLimitsOptions> limits,
    McpCursorSigner cursorSigner)
{
    private const string OrdinalCollation = "DATADICO_ORDINAL";
    private static readonly string FiltersHash = McpCursor.HashFilters(string.Empty);

    public async Task<ListDatasourcesResult> ListAsync(
        int? requestedLimit,
        string? cursor,
        CancellationToken cancellationToken)
    {
        var options = limits.Value;
        var limit = requestedLimit ?? options.DatasourcesPageSizeDefault;
        if (limit < 1 || limit > options.DatasourcesPageSizeMax)
            throw new McpToolException(
                McpErrorCode.InvalidArgument,
                "La limite doit etre comprise dans les bornes autorisees.",
                new[]
                {
                    new
                    {
                        path = "limit",
                        code = "out-of-range",
                        message = $"La valeur doit etre comprise entre 1 et {options.DatasourcesPageSizeMax}.",
                        min = 1,
                        max = options.DatasourcesPageSizeMax,
                    },
                });

        IReadOnlyList<string>? cursorKey = null;
        if (cursor is not null)
        {
            cursorKey = McpCursor.Decode(
                cursorSigner,
                cursor,
                tool: McpToolNames.ListDatasources,
                filtersHash: FiltersHash,
                maxLength: options.CursorMaxLength);
            if (cursorKey.Count != 2
                || !Guid.TryParseExact(cursorKey[0], "D", out _))
                throw McpCursor.Invalid();
        }

        await using var transaction =
            await CatalogTransactions.BeginReadAsync(db, cancellationToken);
        RegisterOrdinalCollation(db);

        var sources = db.Sources.AsNoTracking();
        var total = await sources.CountAsync(cancellationToken);

        if (cursorKey is not null)
        {
            var cursorSourceId = Guid.ParseExact(cursorKey[0], "D");
            var checkpoint = await sources
                .Where(source => source.Id == cursorSourceId)
                .Select(source => new SourceCheckpoint(
                    source.DisplayName,
                    source.Key))
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw McpCursor.Invalid();
            var displayName = checkpoint.DisplayName;
            var key = checkpoint.Key;
            if (!string.Equals(
                    cursorKey[1],
                    McpCursor.HashKey([displayName, key]),
                    StringComparison.Ordinal))
                throw McpCursor.Invalid();
            sources = sources.Where(source =>
                string.Compare(
                    EF.Functions.Collate(source.DisplayName, OrdinalCollation),
                    displayName) > 0
                || source.DisplayName == displayName
                && string.Compare(
                    EF.Functions.Collate(source.Key, OrdinalCollation),
                    key) > 0);
        }

        var rows = await sources
            .OrderBy(source => EF.Functions.Collate(source.DisplayName, OrdinalCollation))
            .ThenBy(source => EF.Functions.Collate(source.Key, OrdinalCollation))
            .Select(source => new SourceRow(
                source.Id,
                source.Key,
                source.DisplayName,
                source.DescriptionStatus == DescriptionStatus.Documented ? source.Description : null,
                source.Engine,
                source.LastImportedAt,
                !string.IsNullOrEmpty(source.Host)))
            .Take(limit + 1)
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > limit;
        if (hasMore)
            rows.RemoveAt(rows.Count - 1);

        var sourceIds = rows.Select(row => row.Id).ToArray();
        var schemaAggregates = sourceIds.Length == 0
            ? []
            : await CatalogVisibility.VisibleObjects(db.CatalogObjects.AsNoTracking())
                .Where(item => sourceIds.Contains(item.SourceId))
                .GroupBy(item => new { item.SourceId, item.Schema })
                .Select(group => new SchemaAggregate(
                    group.Key.SourceId,
                    group.Key.Schema,
                    group.Count()))
                .ToListAsync(cancellationToken);

        var bySource = schemaAggregates
            .GroupBy(item => item.SourceId)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(item => item.Schema, StringComparer.Ordinal).ToList());

        var items = rows.Select(row =>
        {
            var schemas = bySource.TryGetValue(row.Id, out var sourceSchemas)
                ? sourceSchemas
                : [];
            var schemaCount = schemas.Count;
            var exposedSchemas = schemas
                .Take(options.DatasourceSchemaNamesMax)
                .Select(item => item.Schema)
                .ToList();
            return new ListDatasourceItem(
                row.Key,
                row.DisplayName,
                row.Description,
                row.Engine,
                schemaCount,
                exposedSchemas,
                schemaCount > options.DatasourceSchemaNamesMax,
                schemas.Sum(item => item.ObjectCount),
                row.LastImportedAt,
                row.ConnectionConfigured);
        }).ToList();

        var nextCursor = hasMore
            ? McpCursor.Encode(
                cursorSigner,
                McpToolNames.ListDatasources,
                FiltersHash,
                [
                    rows[^1].Id.ToString("D"),
                    McpCursor.HashKey([rows[^1].DisplayName, rows[^1].Key]),
                ],
                options.CursorMaxLength)
            : null;

        await transaction.CommitAsync(cancellationToken);
        return new ListDatasourcesResult(
            items,
            total,
            items.Count,
            limit,
            hasMore,
            nextCursor);
    }

    private static void RegisterOrdinalCollation(CatalogDbContext db)
    {
        var connection = db.Database.GetDbConnection() as SqliteConnection
            ?? throw new InvalidOperationException("Le catalogue MCP attend une connexion SQLite.");
        connection.CreateCollation(
            OrdinalCollation,
            static (left, right) => StringComparer.Ordinal.Compare(left, right));
    }

    private sealed record SourceRow(
        Guid Id,
        string Key,
        string DisplayName,
        string? Description,
        string Engine,
        DateTimeOffset? LastImportedAt,
        bool ConnectionConfigured);

    private sealed record SchemaAggregate(Guid SourceId, string Schema, int ObjectCount);

    private sealed record SourceCheckpoint(string DisplayName, string Key);
}
