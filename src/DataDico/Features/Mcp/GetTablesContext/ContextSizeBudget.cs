using System.Text;
using System.Text.Json;
using DataDico.Shared.Mcp;

namespace DataDico.Features.Mcp.GetTablesContext;

public sealed record ContextSizeItem(TableContext Object, int EstimatedBytes);

public sealed record ContextSizeResult(
    IReadOnlyList<TableContext> Objects,
    IReadOnlyList<NotReturnedTableContext> NotReturned,
    IReadOnlyList<UnavailableTableContext> Unavailable,
    bool Truncated);

public sealed class ContextSizeBudget
{
    public ContextSizeResult Fit(
        string datasource,
        string datasourceName,
        int requested,
        IReadOnlyList<TableContext> candidates,
        IReadOnlyList<UnavailableTableContext> unavailable,
        McpLimitsOptions limits,
        IReadOnlyList<string>? requestedNames = null)
    {
        var selected = new List<TableContext>();
        var omitted = new List<NotReturnedTableContext>();
        var envelopeSize = Measure(CreateResult(
            datasource, datasourceName, requested, [], unavailable, [], limits));
        foreach (var candidate in candidates)
        {
            var objectSize = Measure(candidate);
            var emptyAvailable = limits.ContextMaxResponseBytes - envelopeSize;
            var reason = objectSize > emptyAvailable ? "object-too-large" : "response-size-limit";
            if (Measure(CreateResult(
                    datasource, datasourceName, requested,
                    [.. selected, candidate], unavailable, [], limits)) <= limits.ContextMaxResponseBytes)
            {
                selected.Add(candidate);
                continue;
            }

            omitted.Add(new NotReturnedTableContext(candidate.QualifiedName, reason, objectSize));
        }

        while (true)
        {
            var result = CreateResult(datasource, datasourceName, requested, selected, unavailable, omitted, limits);
            if (Measure(result) <= limits.ContextMaxResponseBytes || selected.Count == 0)
                return CompactEnvelope(
                    datasource, datasourceName, requested, selected, omitted, unavailable, limits, requestedNames);

            var last = selected[^1];
            selected.RemoveAt(selected.Count - 1);
            omitted.Add(new NotReturnedTableContext(
                last.QualifiedName, "response-size-limit", Measure(last)));
        }
    }

    private static ContextSizeResult CompactEnvelope(
        string datasource,
        string datasourceName,
        int requested,
        IReadOnlyList<TableContext> selected,
        IReadOnlyList<NotReturnedTableContext> omitted,
        IReadOnlyList<UnavailableTableContext> unavailable,
        McpLimitsOptions limits,
        IReadOnlyList<string>? requestedNames)
    {
        var compactUnavailable = unavailable.Select(item => item).ToList();
        var compactOmitted = omitted.Select(item => item).ToList();
        var compacted = false;
        if (Fits())
            return Result();

        compacted = true;
        compactUnavailable = compactUnavailable
            .Select(item => item with { Suggestion = null })
            .ToList();
        if (!Fits())
        {
            compactUnavailable = compactUnavailable
                .Select(item => item with { Message = "" })
                .ToList();
        }

        if (!Fits())
        {
            var names = requestedNames
                ?? unavailable.Select(item => item.Requested)
                    .Concat(omitted.Select(item => item.QualifiedName))
                    .ToList();
            var indexes = names
                .Select((name, index) => (name, index))
                .GroupBy(item => item.name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First().index, StringComparer.Ordinal);

            while (!Fits())
            {
                var unavailableCandidate = compactUnavailable
                    .Select((item, index) => (Value: item, Index: index))
                    .Where(item => item.Value.IdentifierEncoding is null)
                    .OrderByDescending(item => item.Value.Requested.Length)
                    .FirstOrDefault();
                if (unavailableCandidate.Value is not null)
                {
                    var item = unavailableCandidate.Value;
                    if (!indexes.TryGetValue(item.Requested, out var requestIndex))
                        throw new InvalidOperationException("Impossible de correler le diagnostic avec la demande.");
                    compactUnavailable[unavailableCandidate.Index] = item with
                    {
                        Requested = $"@{requestIndex}",
                        IdentifierEncoding = "request-index",
                        RequestIndex = requestIndex,
                    };
                    continue;
                }

                var omittedCandidate = compactOmitted
                    .Select((item, index) => (Value: item, Index: index))
                    .Where(item => item.Value.IdentifierEncoding is null)
                    .OrderByDescending(item => item.Value.QualifiedName.Length)
                    .FirstOrDefault();
                if (omittedCandidate.Value is null)
                {
                    throw new InvalidOperationException("Le budget de reponse minimal ne permet pas l'enveloppe.");
                }

                var omittedItem = omittedCandidate.Value;
                if (!indexes.TryGetValue(omittedItem.QualifiedName, out var omittedIndex))
                    throw new InvalidOperationException("Impossible de correler le diagnostic avec la demande.");
                compactOmitted[omittedCandidate.Index] = omittedItem with
                {
                    QualifiedName = $"@{omittedIndex}",
                    IdentifierEncoding = "request-index",
                    RequestIndex = omittedIndex,
                };
            }
        }

        return Result();

        bool Fits() => Measure(CreateResult(
            datasource,
            datasourceName,
            requested,
            selected,
            compactUnavailable,
            compactOmitted,
            limits,
            compacted)) <= limits.ContextMaxResponseBytes;

        ContextSizeResult Result() =>
            new(selected, compactOmitted, compactUnavailable, compacted);
    }

    private static GetTablesContextResult CreateResult(
        string datasource,
        string datasourceName,
        int requested,
        IReadOnlyList<TableContext> objects,
        IReadOnlyList<UnavailableTableContext> unavailable,
        IReadOnlyList<NotReturnedTableContext> notReturned,
        McpLimitsOptions limits,
        bool compacted = false) =>
        new(
            datasource,
            datasourceName,
            requested,
            objects,
            unavailable,
            notReturned,
            compacted || notReturned.Count > 0 || objects.Any(IsTruncated),
            ContextLimits(limits));

    internal static GetTablesContextLimits ContextLimits(McpLimitsOptions limits) =>
        new(
            limits.ContextMaxObjects,
            limits.ContextMaxColumnsPerObject,
            limits.ContextMaxEnumValuesPerColumn,
            limits.ContextMaxIncomingPerObject,
            limits.ContextMaxResponseBytes);

    private static bool IsTruncated(TableContext item) =>
        item.ColumnsTruncated
        || item.Columns.Any(column => column.EnumValuesTruncated)
        || item.ReferencedByTruncated
        || item.BusinessRelationsTruncated;

    internal static int Measure(object value) =>
        Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(value, McpJson.Options));
}
