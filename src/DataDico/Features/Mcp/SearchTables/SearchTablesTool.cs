using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using DataDico.Shared.Mcp;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace DataDico.Features.Mcp.SearchTables;

[McpServerToolType]
public sealed class SearchTablesTool(
    SearchTablesHandler handler,
    McpToolRunner runner)
{
    [McpServerTool(
        Name = McpToolNames.SearchTables,
        Title = "Rechercher tables et vues",
        ReadOnly = true,
        Idempotent = true,
        Destructive = false,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(SearchTablesResult))]
    [Description("Recherche des tables et vues par mot dans le schema, le nom, la description, le domaine ou le commentaire natif. Renvoie des resumes sans colonnes, pagines. Passer les qualifiedName retenus a get_tables_context. Les objets ignores ou retires ne sont jamais renvoyes.")]
    public Task<CallToolResult> SearchTables(
        [Description("Mots a rechercher, au maximum cinq.")]
        string? query = null,
        [Description("Cle de source retournee par list_datasources.")]
        string? datasource = null,
        [Description("Schema exact a filtrer.")]
        string? schema = null,
        [Description("Type d'objet a filtrer: table ou view.")]
        string? kind = null,
        [Description("Nombre maximum d'objets a renvoyer.")]
        int? limit = null,
        [Description("Curseur nextCursor d'une page precedente."),
         MaxLength(McpCursor.MaxLength)]
        string? cursor = null,
        CancellationToken cancellationToken = default) =>
        runner.RunAsync(
            McpToolNames.SearchTables,
            async ct => await handler.SearchAsync(
                query,
                datasource,
                schema,
                kind,
                limit,
                cursor,
                ct),
            cancellationToken);

    public static bool ApplyInputSchemaLimits(JsonNode response, McpLimitsOptions limits)
    {
        var tool = FindTool(response);
        if (tool?["inputSchema"]?["properties"] is not JsonObject properties)
            return false;

        if (properties["query"] is JsonObject query)
            query["maxLength"] = limits.SearchQueryMaxLength;
        if (properties["schema"] is JsonObject schema)
            schema["maxLength"] = limits.NameMaxLength;
        if (properties["kind"] is JsonObject kind)
            kind["enum"] = new JsonArray("table", "view");
        if (properties["limit"] is JsonObject limit)
        {
            limit["minimum"] = 1;
            limit["maximum"] = limits.SearchPageSizeMax;
            limit["default"] = limits.SearchPageSizeDefault;
        }
        if (properties["cursor"] is JsonObject cursor)
            cursor["maxLength"] = limits.CursorMaxLength;
        return true;
    }

    private static JsonObject? FindTool(JsonNode node)
    {
        if (node is JsonObject value)
        {
            if (value["name"] is JsonValue name
                && name.TryGetValue<string>(out var toolName)
                && toolName == McpToolNames.SearchTables)
                return value;
            foreach (var property in value)
                if (property.Value is not null && FindTool(property.Value) is { } nested)
                    return nested;
        }
        else if (node is JsonArray array)
        {
            foreach (var item in array)
                if (item is not null && FindTool(item) is { } nested)
                    return nested;
        }
        return null;
    }
}
