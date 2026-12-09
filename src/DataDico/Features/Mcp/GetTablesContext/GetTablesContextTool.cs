using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using DataDico.Shared.Mcp;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace DataDico.Features.Mcp.GetTablesContext;

[McpServerToolType]
public sealed class GetTablesContextTool(
    GetTablesContextHandler handler,
    McpToolRunner runner)
{
    [McpServerTool(
        Name = McpToolNames.GetTablesContext,
        Title = "Contexte detaille d'objets choisis",
        ReadOnly = true,
        Idempotent = true,
        Destructive = false,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(GetTablesContextResult))]
    [Description("Renvoie colonnes, types, descriptions, valeurs documentees, sensibilite, cles (y compris composites), FK physiques et relations metier valides pour une liste courte d'objets d'une source (noms qualifies issus de search_tables, 10 au plus). Les objets inconnus, ignores ou retires sont signales dans unavailable ; les limites atteintes sont signalees, jamais masquees.")]
    public Task<CallToolResult> GetTablesContext(
        [Description("Cle de source retournee par list_datasources.")]
        string? datasource = null,
        [Description("Un a dix noms qualifies schema.nom issus de search_tables.")]
        string[]? tables = null,
        [Description("Inclure les index au format du contrat JSON 1.0.")]
        bool includeIndexes = false,
        CancellationToken cancellationToken = default) =>
        runner.RunAsync(
            McpToolNames.GetTablesContext,
            async ct => await handler.GetAsync(
                datasource,
                tables,
                includeIndexes,
                ct),
            cancellationToken);

    public static bool ApplyInputSchemaLimits(JsonNode response, McpLimitsOptions limits)
    {
        var tool = SearchTablesToolLikeFind(response);
        if (tool?["inputSchema"]?["properties"] is not JsonObject properties)
            return false;

        if (properties["tables"] is JsonObject tables)
        {
            tables["minItems"] = 1;
            tables["maxItems"] = limits.ContextMaxObjects;
            if (tables["items"] is JsonObject items)
                items["maxLength"] = limits.QualifiedNameMaxLength;
        }
        return true;
    }

    private static JsonObject? SearchTablesToolLikeFind(JsonNode node)
    {
        if (node is JsonObject value)
        {
            if (value["name"] is JsonValue name
                && name.TryGetValue<string>(out var toolName)
                && toolName == McpToolNames.GetTablesContext)
                return value;
            foreach (var property in value)
                if (property.Value is not null && SearchTablesToolLikeFind(property.Value) is { } nested)
                    return nested;
        }
        else if (node is JsonArray array)
        {
            foreach (var item in array)
                if (item is not null && SearchTablesToolLikeFind(item) is { } nested)
                    return nested;
        }
        return null;
    }
}
