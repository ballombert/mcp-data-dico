using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Mcp;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DataDico.Features.Mcp.SearchTables;

public sealed class SearchTablesHandler(
    CatalogDbContext db,
    IOptions<McpLimitsOptions> limits,
    McpCursorSigner cursorSigner)
{
    private const string OrdinalCollation = "DATADICO_ORDINAL";
    private static readonly MethodInfo LikeMethod = typeof(DbFunctionsExtensions)
        .GetMethods()
        .Single(method =>
            method.Name == nameof(DbFunctionsExtensions.Like)
            && method.GetParameters() is
            [
                { ParameterType: var functionsType },
                { ParameterType: var matchType },
                { ParameterType: var patternType },
                { ParameterType: var escapeType },
            ]
            && functionsType == typeof(DbFunctions)
            && matchType == typeof(string)
            && patternType == typeof(string)
            && escapeType == typeof(string));

    public async Task<SearchTablesResult> SearchAsync(
        string? query,
        string? datasource,
        string? schema,
        string? kind,
        int? requestedLimit,
        string? cursor,
        CancellationToken cancellationToken)
    {
        var options = limits.Value;
        var normalizedQuery = NormalizeQuery(query);
        var terms = normalizedQuery.Length == 0
            ? []
            : normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var limit = requestedLimit ?? options.SearchPageSizeDefault;
        var validationDetails = Validate(
            normalizedQuery,
            terms,
            schema,
            kind,
            limit,
            options);
        if (validationDetails.Count > 0)
            throw new McpToolException(
                McpErrorCode.InvalidArgument,
                "Un ou plusieurs arguments sont invalides.",
                validationDetails);

        var filtersHash = McpCursor.HashFilters(
            [
                normalizedQuery,
                datasource ?? string.Empty,
                schema ?? string.Empty,
                kind ?? string.Empty,
            ]);
        IReadOnlyList<string>? cursorKey = null;
        if (cursor is not null)
        {
            cursorKey = McpCursor.Decode(
                cursorSigner,
                cursor,
                McpToolNames.SearchTables,
                filtersHash,
                options.CursorMaxLength);
            if (cursorKey.Count != 3
                || !int.TryParse(
                    cursorKey[0],
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var rank)
                || rank is not (0 or 1)
                || !long.TryParse(
                    cursorKey[1],
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var objectId)
                || objectId < 1)
                throw McpCursor.Invalid();
        }

        await using var transaction =
            await CatalogTransactions.BeginReadAsync(db, cancellationToken);
        RegisterOrdinalCollation(db);

        Guid? sourceId = null;
        if (datasource is not null)
        {
            sourceId = await db.Sources
                .AsNoTracking()
                .Where(source => source.Key == datasource)
                .Select(source => (Guid?)source.Id)
                .SingleOrDefaultAsync(cancellationToken);
            if (sourceId is null)
                throw new McpToolException(
                    McpErrorCode.DatasourceNotFound,
                    "La source demandee est introuvable.");
        }

        var patterns = terms
            .Select(term => $"%{EscapeLike(term)}%")
            .ToArray();
        var objects = CatalogVisibility.VisibleObjects(
            db.CatalogObjects.AsNoTracking());

        if (sourceId is { } resolvedSourceId)
            objects = objects.Where(item => item.SourceId == resolvedSourceId);
        if (schema is not null)
            objects = objects.Where(item => item.Schema == schema);
        if (kind is not null)
            objects = objects.Where(item => item.Kind == kind);
        foreach (var pattern in patterns)
            objects = objects.Where(BuildTermPredicate(pattern));

        var total = await objects.CountAsync(cancellationToken);
        if (cursorKey is not null)
        {
            var cursorRank = int.Parse(
                cursorKey[0],
                NumberStyles.None,
                CultureInfo.InvariantCulture);
            var cursorObjectId = long.Parse(
                cursorKey[1],
                NumberStyles.None,
                CultureInfo.InvariantCulture);
            var checkpoint = await db.CatalogObjects
                .AsNoTracking()
                .Where(item => item.Id == cursorObjectId)
                .Select(item => new CursorCheckpoint(
                    item.Schema,
                    item.Name,
                    item.Source!.Key))
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw McpCursor.Invalid();
            if (!string.Equals(
                    cursorKey[2],
                    McpCursor.HashKey(
                    [
                        cursorRank.ToString(CultureInfo.InvariantCulture),
                        checkpoint.Schema,
                        checkpoint.Name,
                        checkpoint.SourceKey,
                    ]),
                    StringComparison.Ordinal))
                throw McpCursor.Invalid();
            objects = objects.Where(BuildCursorPredicate(
                patterns,
                cursorRank,
                checkpoint.Schema,
                checkpoint.Name,
                checkpoint.SourceKey));
        }

        var rows = await objects
            .OrderBy(BuildRankSelector(patterns))
            .ThenBy(row => EF.Functions.Collate(row.Schema, OrdinalCollation))
            .ThenBy(row => EF.Functions.Collate(row.Name, OrdinalCollation))
            .ThenBy(row => EF.Functions.Collate(row.Source!.Key, OrdinalCollation))
            .Take(limit + 1)
            .Select(BuildProjection(patterns))
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > limit;
        if (hasMore)
            rows.RemoveAt(rows.Count - 1);

        var objectIds = rows.Select(row => row.Id).ToArray();
        var columnCounts = objectIds.Length == 0
            ? new Dictionary<long, int>()
            : await db.CatalogColumns
                .AsNoTracking()
                .Where(column =>
                    objectIds.Contains(column.ObjectId)
                    && column.Status == CatalogStatus.Active)
                .GroupBy(column => column.ObjectId)
                .Select(group => new
                {
                    ObjectId = group.Key,
                    Count = group.Count(),
                })
                .ToDictionaryAsync(
                    item => item.ObjectId,
                    item => item.Count,
                    cancellationToken);

        var items = rows.Select(row =>
        {
            var (summary, summarySource, summaryTruncated) =
                Summary(row.Description, row.DescriptionStatus, row.NativeComment, options.SummaryMaxChars);
            return new SearchTableItem(
                row.SourceKey,
                row.SourceName,
                row.Schema,
                row.Name,
                QualifiedName.Format(row.Schema, row.Name),
                row.Kind,
                row.Domain,
                summary,
                summarySource,
                summaryTruncated,
                columnCounts.GetValueOrDefault(row.Id),
                MatchedIn(row, terms));
        }).ToList();

        var nextCursor = hasMore
            ? McpCursor.Encode(
                cursorSigner,
                McpToolNames.SearchTables,
                filtersHash,
                [
                    rows[^1].Rank.ToString(CultureInfo.InvariantCulture),
                    rows[^1].Id.ToString(CultureInfo.InvariantCulture),
                    McpCursor.HashKey(
                    [
                        rows[^1].Rank.ToString(CultureInfo.InvariantCulture),
                        rows[^1].Schema,
                        rows[^1].Name,
                        rows[^1].SourceKey,
                    ]),
                ],
                options.CursorMaxLength)
            : null;

        await transaction.CommitAsync(cancellationToken);
        return new SearchTablesResult(
            items,
            total,
            items.Count,
            limit,
            hasMore,
            nextCursor);
    }

    private static List<object> Validate(
        string query,
        IReadOnlyList<string> terms,
        string? schema,
        string? kind,
        int limit,
        McpLimitsOptions options)
    {
        var details = new List<object>();
        if (query.Length > options.SearchQueryMaxLength)
            details.Add(new
            {
                path = "query",
                code = "too-long",
                message = $"La valeur ne doit pas depasser {options.SearchQueryMaxLength} caracteres.",
                max = options.SearchQueryMaxLength,
            });
        if (terms.Count > options.SearchMaxTerms)
            details.Add(new
            {
                path = "query",
                code = "invalid-value",
                message = $"La recherche accepte au plus {options.SearchMaxTerms} mots.",
                max = options.SearchMaxTerms,
            });
        if (schema is not null && schema.Length == 0)
            details.Add(new
            {
                path = "schema",
                code = "invalid-value",
                message = "Le schema doit contenir au moins un caractere.",
                min = 1,
                max = options.NameMaxLength,
            });
        if (schema is { Length: > 0 } && schema.Length > options.NameMaxLength)
            details.Add(new
            {
                path = "schema",
                code = "too-long",
                message = $"La valeur ne doit pas depasser {options.NameMaxLength} caracteres.",
                max = options.NameMaxLength,
            });
        if (kind is not null and not ("table" or "view"))
            details.Add(new
            {
                path = "kind",
                code = "invalid-value",
                message = "La valeur doit etre table ou view.",
            });
        if (limit is < 1 || limit > options.SearchPageSizeMax)
            details.Add(new
            {
                path = "limit",
                code = "out-of-range",
                message = $"La valeur doit etre comprise entre 1 et {options.SearchPageSizeMax}.",
                min = 1,
                max = options.SearchPageSizeMax,
            });
        return details;
    }

    private static string NormalizeQuery(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return string.Empty;
        return string.Join(
            ' ',
            query.Trim().Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries));
    }

    public static string EscapeLike(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private static Expression<Func<CatalogObject, bool>> BuildTermPredicate(string pattern)
    {
        return item =>
            EF.Functions.Like(item.Schema, pattern, "\\")
            || EF.Functions.Like(item.Name, pattern, "\\")
            || item.Description != null
            && EF.Functions.Like(item.Description, pattern, "\\")
            || item.Domain != null
            && EF.Functions.Like(item.Domain, pattern, "\\")
            || item.NativeComment != null
            && EF.Functions.Like(item.NativeComment, pattern, "\\");
    }

    private static Expression<Func<CatalogObject, SearchSqlRow>> BuildProjection(
        IReadOnlyList<string> patterns)
    {
        var item = Expression.Parameter(typeof(CatalogObject), "item");
        var source = Expression.Property(item, nameof(CatalogObject.Source));
        var rankCondition = BuildNameRankCondition(item, patterns);

        var constructor = typeof(SearchSqlRow).GetConstructors().Single();
        var body = Expression.New(
            constructor,
            Expression.Property(item, nameof(CatalogObject.Id)),
            Expression.Property(source, nameof(Source.Key)),
            Expression.Property(source, nameof(Source.DisplayName)),
            Expression.Property(item, nameof(CatalogObject.Schema)),
            Expression.Property(item, nameof(CatalogObject.Name)),
            Expression.Property(item, nameof(CatalogObject.Kind)),
            Expression.Property(item, nameof(CatalogObject.NativeComment)),
            Expression.Property(item, nameof(CatalogObject.Description)),
            Expression.Property(item, nameof(CatalogObject.DescriptionStatus)),
            Expression.Property(item, nameof(CatalogObject.Domain)),
            Expression.Condition(
                rankCondition,
                Expression.Constant(0),
                Expression.Constant(1)));
        return Expression.Lambda<Func<CatalogObject, SearchSqlRow>>(body, item);
    }

    private static Expression<Func<CatalogObject, int>> BuildRankSelector(
        IReadOnlyList<string> patterns)
    {
        var item = Expression.Parameter(typeof(CatalogObject), "item");
        return Expression.Lambda<Func<CatalogObject, int>>(
            Expression.Condition(
                BuildNameRankCondition(item, patterns),
                Expression.Constant(0),
                Expression.Constant(1)),
            item);
    }

    private static Expression<Func<CatalogObject, bool>> BuildCursorPredicate(
        IReadOnlyList<string> patterns,
        int cursorRank,
        string cursorSchema,
        string cursorName,
        string cursorSourceKey)
    {
        var item = Expression.Parameter(typeof(CatalogObject), "item");
        var rank = Expression.Condition(
            BuildNameRankCondition(item, patterns),
            Expression.Constant(0),
            Expression.Constant(1));
        var schema = Expression.Property(item, nameof(CatalogObject.Schema));
        var name = Expression.Property(item, nameof(CatalogObject.Name));
        var sourceKey = Expression.Property(
            Expression.Property(item, nameof(CatalogObject.Source)),
            nameof(Source.Key));
        var keyIsGreater =
            Or(
                IsOrdinalGreater(schema, cursorSchema),
                And(
                    Expression.Equal(schema, Expression.Constant(cursorSchema)),
                    Or(
                        IsOrdinalGreater(name, cursorName),
                        And(
                            Expression.Equal(name, Expression.Constant(cursorName)),
                            IsOrdinalGreater(sourceKey, cursorSourceKey)))));
        var body = Or(
            Expression.GreaterThan(rank, Expression.Constant(cursorRank)),
            And(
                Expression.Equal(rank, Expression.Constant(cursorRank)),
                keyIsGreater));
        return Expression.Lambda<Func<CatalogObject, bool>>(body, item);
    }

    private static Expression BuildNameRankCondition(
        ParameterExpression item,
        IReadOnlyList<string> patterns)
    {
        Expression condition = Expression.Constant(true);
        foreach (var pattern in patterns)
            condition = And(
                condition,
                Expression.Call(
                    LikeMethod,
                    Expression.Property(null, typeof(EF), nameof(EF.Functions)),
                    Expression.Property(item, nameof(CatalogObject.Name)),
                    Expression.Constant(pattern),
                    Expression.Constant("\\")));
        return condition;
    }

    private static Expression IsOrdinalGreater(Expression left, string right) =>
        Expression.GreaterThan(
            Expression.Call(
                typeof(string).GetMethod(
                    nameof(string.Compare),
                    [typeof(string), typeof(string)])!,
                Expression.Call(
                    typeof(RelationalDbFunctionsExtensions),
                    nameof(RelationalDbFunctionsExtensions.Collate),
                    [typeof(string)],
                    Expression.Property(null, typeof(EF), nameof(EF.Functions)),
                    left,
                    Expression.Constant(OrdinalCollation)),
                Expression.Constant(right)),
            Expression.Constant(0));

    private static void RegisterOrdinalCollation(CatalogDbContext db)
    {
        var connection = db.Database.GetDbConnection() as SqliteConnection
            ?? throw new InvalidOperationException("Le catalogue MCP attend une connexion SQLite.");
        connection.CreateCollation(
            OrdinalCollation,
            static (left, right) => StringComparer.Ordinal.Compare(left, right));
    }

    private static BinaryExpression And(Expression left, Expression right) =>
        Expression.AndAlso(left, right);

    private static BinaryExpression Or(Expression left, Expression right) =>
        Expression.OrElse(left, right);

    private static (
        string? Summary,
        string? SummarySource,
        bool SummaryTruncated) Summary(
        string? description,
        string descriptionStatus,
        string? nativeComment,
        int maximumLength)
    {
        var summary = descriptionStatus == DescriptionStatus.Documented
            ? description
            : nativeComment;
        var summarySource = descriptionStatus == DescriptionStatus.Documented
            ? "annotation"
            : nativeComment is not null
                ? "native"
                : null;
        if (summary is null || summary.Length <= maximumLength)
            return (summary, summarySource, false);

        var length = maximumLength;
        if (char.IsHighSurrogate(summary[length - 1]))
            length--;
        return (summary[..length], summarySource, true);
    }

    private static IReadOnlyList<string> MatchedIn(
        SearchSqlRow row,
        IReadOnlyList<string> terms)
    {
        if (terms.Count == 0)
            return [];

        var matched = new List<string>(5);
        if (terms.Any(term => AsciiContains(row.Schema, term)))
            matched.Add("schema");
        if (terms.Any(term => AsciiContains(row.Name, term)))
            matched.Add("name");
        if (row.Description is not null && terms.Any(term => AsciiContains(row.Description, term)))
            matched.Add("description");
        if (row.Domain is not null && terms.Any(term => AsciiContains(row.Domain, term)))
            matched.Add("domain");
        if (row.NativeComment is not null && terms.Any(term => AsciiContains(row.NativeComment, term)))
            matched.Add("nativeComment");
        return matched;
    }

    private static bool AsciiContains(string value, string term)
    {
        if (term.Length == 0)
            return true;
        for (var start = 0; start <= value.Length - term.Length; start++)
        {
            var matches = true;
            for (var offset = 0; offset < term.Length; offset++)
            {
                if (FoldAscii(value[start + offset]) != FoldAscii(term[offset]))
                {
                    matches = false;
                    break;
                }
            }
            if (matches)
                return true;
        }
        return false;
    }

    private static char FoldAscii(char value) =>
        value is >= 'a' and <= 'z'
            ? (char)(value - ('a' - 'A'))
            : value;

    private sealed record SearchSqlRow(
        long Id,
        string SourceKey,
        string SourceName,
        string Schema,
        string Name,
        string Kind,
        string? NativeComment,
        string? Description,
        string DescriptionStatus,
        string? Domain,
        int Rank);

    private sealed record CursorCheckpoint(
        string Schema,
        string Name,
        string SourceKey);
}
