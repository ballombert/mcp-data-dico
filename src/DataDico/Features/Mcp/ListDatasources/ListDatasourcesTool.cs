using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using DataDico.Shared.Mcp;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace DataDico.Features.Mcp.ListDatasources;

[McpServerToolType]
public sealed class ListDatasourcesTool(
    ListDatasourcesHandler handler,
    McpToolRunner runner)
{
    [McpServerTool(
        Name = McpToolNames.ListDatasources,
        Title = "Lister les sources du dictionnaire",
        ReadOnly = true,
        Idempotent = true,
        Destructive = false,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(ListDatasourcesResult))]
    [Description("Liste les sources documentees (cle, nom, description, moteur, volumetrie). Ne renvoie ni schema detaille ni information de connexion. Utiliser la cle `datasource` dans search_tables et get_tables_context.")]
    public Task<CallToolResult> ListDatasources(
        [Description("Nombre maximum de sources a renvoyer.")]
        int? limit = null,
        [Description("Curseur nextCursor d'une page precedente."),
         MaxLength(McpCursor.MaxLength)]
        string? cursor = null,
        CancellationToken cancellationToken = default) =>
        runner.RunAsync(
            McpToolNames.ListDatasources,
            async ct => await handler.ListAsync(limit, cursor, ct),
            cancellationToken);

    public static bool ApplyInputSchemaLimits(JsonNode response, McpLimitsOptions limits)
    {
        var tool = FindTool(response);
        if (tool?["inputSchema"]?["properties"] is not JsonObject properties
            || properties["limit"] is not JsonObject limit)
            return false;

        if (properties["cursor"] is JsonObject cursor)
            cursor["maxLength"] = limits.CursorMaxLength;
        limit["minimum"] = 1;
        limit["maximum"] = limits.DatasourcesPageSizeMax;
        limit["default"] = limits.DatasourcesPageSizeDefault;
        limit["description"] =
            $"Nombre maximum de sources a renvoyer (1 a {limits.DatasourcesPageSizeMax}, " +
            $"{limits.DatasourcesPageSizeDefault} par defaut).";
        return true;
    }

    private static JsonObject? FindTool(JsonNode node)
    {
        if (node is JsonObject value)
        {
            if (value["name"] is JsonValue name
                && name.TryGetValue<string>(out var toolName)
                && toolName == McpToolNames.ListDatasources)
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
