namespace DataDico.Shared.Mcp;

public static class McpToolNames
{
    public const string ListDatasources = "list_datasources";
    public const string SearchTables = "search_tables";
    public const string GetTablesContext = "get_tables_context";

    public static IReadOnlyList<string> Delivered { get; } =
        Array.AsReadOnly(new[]
        {
            ListDatasources,
            SearchTables,
            GetTablesContext,
        });
}
