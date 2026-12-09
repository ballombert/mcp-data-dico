using DataDico.Features.Mcp.ListDatasources;
using DataDico.Features.Mcp.SearchTables;
using DataDico.Features.Mcp.GetTablesContext;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Microsoft.Extensions.Options;
using System.Text.Json.Nodes;

namespace DataDico.Shared.Mcp;

public static class McpServerSetup
{
    public const string Instructions =
        "Utiliser list_datasources pour choisir une source, search_tables pour trouver des objets, puis get_tables_context sur une liste courte de noms qualifies. Les objets ignores ou retires ne sont jamais exposes.";

    public static IMcpServerBuilder AddDataDicoMcpServer(this IServiceCollection services)
    {
        services.AddScoped<McpToolRunner>();
        services.AddSingleton<McpCursorSigner>();
        services.AddScoped<ListDatasourcesHandler>();
        services.AddScoped<SearchTablesHandler>();
        services.AddScoped<GetTablesContextHandler>();
        services.AddSingleton<ContextSizeBudget>();
        services.AddOptions<McpLimitsOptions>()
            .BindConfiguration("DataDico:Limits:Mcp")
            .ValidateDataAnnotations()
            .Validate(options => options.DatasourcesPageSizeDefault <= options.DatasourcesPageSizeMax,
                "DatasourcesPageSizeDefault doit etre inferieur ou egal a DatasourcesPageSizeMax.")
            .Validate(options => options.SearchPageSizeDefault <= options.SearchPageSizeMax,
                "SearchPageSizeDefault doit etre inferieur ou egal a SearchPageSizeMax.")
            .ValidateOnStart();

        return services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation
                {
                    Name = "datadico",
                    Version = AppVersion.Current,
                };
                options.ServerInstructions = Instructions;
                options.Capabilities = new ServerCapabilities
                {
                    Tools = new ToolsCapability(),
                };
                options.Handlers = new McpServerHandlers();
                options.Filters.Message.IncomingFilters.Add(RejectLoggingSetLevel);
                options.Filters.Message.OutgoingFilters.Add(ApplyToolSchemas);
                options.Filters.Message.OutgoingFilters.Add(RemoveLoggingCapability);
            })
            .WithTools<ListDatasourcesTool>(McpJson.Options)
            .WithTools<SearchTablesTool>(McpJson.Options)
            .WithTools<GetTablesContextTool>(McpJson.Options);
    }

    private static McpMessageFilter RejectLoggingSetLevel => next =>
        async (context, cancellationToken) =>
        {
            if (context.JsonRpcMessage is JsonRpcRequest
                {
                    Method: "logging/setLevel",
                })
            {
                throw new McpProtocolException(
                    "The method 'logging/setLevel' is not supported.",
                    ModelContextProtocol.McpErrorCode.MethodNotFound);
            }

            await next(context, cancellationToken);
        };

    private static McpMessageFilter ApplyToolSchemas => next =>
        async (context, cancellationToken) =>
        {
            if (context.JsonRpcMessage is JsonRpcResponse { Result: JsonNode sourceResult } response
                && JsonNode.Parse(sourceResult.ToJsonString()) is { } result)
            {
                var limits = context.Services!
                    .GetRequiredService<IOptions<McpLimitsOptions>>()
                    .Value;
                if (ListDatasourcesTool.ApplyInputSchemaLimits(result, limits)
                    | SearchTablesTool.ApplyInputSchemaLimits(result, limits)
                    | GetTablesContextTool.ApplyInputSchemaLimits(result, limits))
                    response.Result = result;
            }
            await next(context, cancellationToken);
        };

    private static McpMessageFilter RemoveLoggingCapability => next =>
        async (context, cancellationToken) =>
        {
            if (context.JsonRpcMessage is JsonRpcResponse { Result: JsonObject result } &&
                result["capabilities"] is JsonObject capabilities)
            {
                capabilities.Remove("logging");
            }

            await next(context, cancellationToken);
        };

    private static class AppVersion
    {
        public static string Current { get; } =
            typeof(McpServerSetup).Assembly.GetName().Version is { } version
                ? $"{version.Major}.{version.Minor}.{version.Build}"
                : "0.0.0";
    }
}
