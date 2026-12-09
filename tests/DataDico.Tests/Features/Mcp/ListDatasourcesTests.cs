using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.Json;
using DataDico.Shared.Catalog;
using DataDico.Shared.Introspection;
using DataDico.Shared.Mcp;
using DataDico.Tests.Infrastructure;
using DataDico.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;

namespace DataDico.Tests.Features.Mcp;

[Collection(EnvironmentCollection.Name)]
public class ListDatasourcesTests
{
    [Fact]
    public async Task Lists_keys_and_descriptions_of_imported_sources()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddDefaultAsync);

        var result = await CallAsync(catalog);
        var payload = Success(result);
        var items = payload.GetProperty("items").EnumerateArray().ToList();

        Assert.Equal(3, items.Count);
        Assert.Contains(items, item =>
            item.GetProperty("datasource").GetString() == CatalogSeed.CrmKey
            && item.GetProperty("displayName").GetString() == "CRM"
            && item.GetProperty("description").GetString() == "Base commerciale : clients, commandes");
        Assert.Contains(items, item =>
            item.GetProperty("datasource").GetString() == CatalogSeed.ErpKey
            && item.GetProperty("description").GetString() == "Catalogue ERP importe hors ligne");
        Assert.Null(payload.GetProperty("items")[2].GetProperty("description").GetString());
    }

    [Fact]
    public async Task Result_contains_no_object_or_column_detail()
    {
        var interceptor = new CommandRecorder();
        await using var catalog = await McpCatalog.CreateAsync(
            CatalogSeed.AddDefaultAsync,
            services => services.AddSingleton<IInterceptor>(interceptor));

        var result = await CallAsync(catalog);
        var json = Success(result).GetRawText();

        Assert.DoesNotContain("\"objects\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"columns\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"foreignKeys\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain(
            interceptor.Commands,
            command => command.Contains("CatalogColumns", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Counts_exclude_ignored_and_retired_objects()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddDefaultAsync);

        var payload = Success(await CallAsync(catalog));
        var crm = payload.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("displayName").GetString() == "CRM");

        Assert.Equal(2, crm.GetProperty("schemaCount").GetInt32());
        Assert.Equal(2, crm.GetProperty("objectCount").GetInt32());
        Assert.Equal(["dd_ref", "dd_sales"], crm.GetProperty("schemas")
            .EnumerateArray().Select(item => item.GetString()!).ToArray());
        Assert.False(crm.GetProperty("schemasTruncated").GetBoolean());
    }

    [Fact]
    public async Task Connected_and_offline_sources_are_both_listed()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddDefaultAsync);

        var items = Success(await CallAsync(catalog)).GetProperty("items").EnumerateArray().ToList();
        var crm = items.Single(item => item.GetProperty("displayName").GetString() == "CRM");
        var erp = items.Single(item => item.GetProperty("displayName").GetString() == "ERP");
        var empty = items.Single(item => item.GetProperty("displayName").GetString() == "Vide");

        Assert.True(crm.GetProperty("connectionConfigured").GetBoolean());
        Assert.False(erp.GetProperty("connectionConfigured").GetBoolean());
        Assert.Equal(JsonValueKind.String, erp.GetProperty("lastImportedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("lastImportedAt").ValueKind);
        Assert.Equal(JsonValueKind.String, crm.GetProperty("lastImportedAt").ValueKind);
    }

    [Fact]
    public async Task No_connection_field_or_secret_in_response()
    {
        const string secretName = "DATADICO_SECRET_CRM_PWD";
        const string sentinel = "S3cr3t-Sentinel";
        var previous = Environment.GetEnvironmentVariable(secretName);
        try
        {
            Environment.SetEnvironmentVariable(secretName, sentinel);
            await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddDefaultAsync);

            var result = await CallAsync(catalog);
            var structured = Success(result).GetRawText();
            var text = Text(result);
            var json = structured + text;

            Assert.Equal(sentinel, Environment.GetEnvironmentVariable(secretName));
            Assert.DoesNotContain("db.internal", json);
            Assert.DoesNotContain("crm_ro", json);
            Assert.DoesNotContain("CRM_PWD", json);
            Assert.DoesNotContain(sentinel, json);
            foreach (var property in new[]
                     {
                         "id", "host", "port", "database", "username", "secretRef",
                         "encrypt", "trustServerCertificate", "aliases", "externalKey",
                         "connectionString",
                     })
                Assert.DoesNotContain($"\"{property}\"", json);
            using var structuredDocument = JsonDocument.Parse(structured);
            using var textDocument = JsonDocument.Parse(text);
            Assert.True(JsonElement.DeepEquals(
                structuredDocument.RootElement,
                textDocument.RootElement));
        }
        finally
        {
            Environment.SetEnvironmentVariable(secretName, previous);
        }
    }

    [Fact]
    public async Task Never_opens_source_connection()
    {
        var introspector = new FakeIntrospector { FailIfCalled = true };
        await using var catalog = await McpCatalog.CreateAsync(
            CatalogSeed.AddDefaultAsync,
            services => services.AddSingleton<IIntrospectorFactory>(introspector));

        var result = await CallAsync(catalog);

        Assert.False(result.IsError);
        Assert.Equal(0, introspector.Calls);
    }

    [Fact]
    public async Task Pages_through_all_sources_without_loss()
    {
        await using var catalog = await McpCatalog.CreateAsync(db => CatalogSeed.AddSourcesAsync(db, 205));
        var keys = new List<string>();
        string? cursor = null;
        var page = 0;

        do
        {
            var arguments = new Dictionary<string, object?> { ["limit"] = 100 };
            if (cursor is not null)
                arguments["cursor"] = cursor;
            var payload = Success(await CallAsync(catalog, arguments));
            keys.AddRange(payload.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("datasource").GetString()!));
            Assert.Equal(205, payload.GetProperty("total").GetInt32());
            cursor = payload.GetProperty("nextCursor").GetString();
            if (payload.GetProperty("hasMore").GetBoolean())
                Assert.NotNull(cursor);
            else
                Assert.Null(cursor);
            page++;
        } while (cursor is not null);

        Assert.Equal(3, page);
        Assert.Equal(205, keys.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(200)]
    public async Task Limit_boundaries_are_accepted(int limit)
    {
        await using var catalog = await McpCatalog.CreateAsync(db => CatalogSeed.AddSourcesAsync(db, 201));

        var payload = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["limit"] = limit }));

        Assert.Equal(limit, payload.GetProperty("limit").GetInt32());
        Assert.Equal(limit, payload.GetProperty("returned").GetInt32());
    }

    [Fact]
    public async Task Truncates_schema_names_after_fifty()
    {
        await using var catalog = await McpCatalog.CreateAsync(db => AddSchemasAsync(db, 51));

        var item = Assert.Single(Success(await CallAsync(catalog))
            .GetProperty("items")
            .EnumerateArray()
            .ToList());

        Assert.Equal(51, item.GetProperty("schemaCount").GetInt32());
        Assert.Equal(50, item.GetProperty("schemas").GetArrayLength());
        Assert.True(item.GetProperty("schemasTruncated").GetBoolean());
        Assert.Equal(
            Enumerable.Range(0, 50).Select(index => $"schema-{index:D2}"),
            item.GetProperty("schemas").EnumerateArray().Select(schema => schema.GetString()));
        Assert.Equal(51, item.GetProperty("objectCount").GetInt32());
    }

    [Fact]
    public async Task Pages_sources_with_net_ordinal_order()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddOrdinalSourcesAsync);
        var expected = new[]
        {
            ("Equal", "\U00010000"),
            ("Equal", "\uE000"),
            ("\U00010000", "z2"),
            ("\uE000", "z1"),
        };
        var actual = new List<(string DisplayName, string Key)>();
        string? cursor = null;

        do
        {
            var arguments = new Dictionary<string, object?> { ["limit"] = 1 };
            if (cursor is not null)
                arguments["cursor"] = cursor;
            var payload = Success(await CallAsync(catalog, arguments));
            var item = Assert.Single(payload.GetProperty("items").EnumerateArray());
            actual.Add((
                item.GetProperty("displayName").GetString()!,
                item.GetProperty("datasource").GetString()!));
            cursor = payload.GetProperty("nextCursor").GetString();
        } while (cursor is not null);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task Count_page_and_aggregates_share_one_transaction()
    {
        var transaction = new TransactionRecorder();
        var commands = new QueryTransactionRecorder();
        await using var catalog = await McpCatalog.CreateAsync(
            CatalogSeed.AddDefaultAsync,
            services =>
            {
                services.AddSingleton<IInterceptor>(transaction);
                services.AddSingleton<IInterceptor>(commands);
            });

        Success(await CallAsync(catalog));

        Assert.Equal(1, transaction.Started);
        Assert.Equal(1, transaction.Committed);
        Assert.Equal(3, commands.TransactionIds.Count);
        Assert.All(commands.TransactionIds, transactionId => Assert.NotNull(transactionId));
        Assert.Single(commands.TransactionIds.Distinct());
    }

    [Fact]
    public async Task Concurrent_write_does_not_change_current_snapshot()
    {
        var interceptor = new AfterCountInterceptor();
        await using var catalog = await McpCatalog.CreateAsync(
            CatalogSeed.AddDefaultAsync,
            services => services.AddSingleton<IInterceptor>(interceptor));
        interceptor.AfterCount = () => AddOneSourceAsync(catalog.DataDir);

        var payload = Success(await CallAsync(catalog));

        Assert.True(interceptor.Wrote);
        Assert.Equal(3, payload.GetProperty("total").GetInt32());
        Assert.Equal(3, payload.GetProperty("returned").GetInt32());
        Assert.Equal(4, await SourceCountAsync(catalog.DataDir));
    }

    [Theory]
    [InlineData("catalog-busy")]
    [InlineData("catalog-unavailable")]
    [InlineData("unexpected")]
    public async Task Catalog_failures_are_mapped_without_leaking_details(string code)
    {
        const string secret = "S3cr3t-Sentinel";
        Exception exception = code switch
        {
            McpErrorCode.CatalogBusy => new SqliteException($"database locked db.internal {secret}", 5),
            McpErrorCode.CatalogUnavailable => new SqliteException($"disk failure db.internal {secret}", 1),
            McpErrorCode.Unexpected => new InvalidOperationException($"unexpected db.internal {secret}"),
            _ => throw new ArgumentOutOfRangeException(nameof(code)),
        };
        var interceptor = new ThrowingQueryInterceptor(exception);
        await using var catalog = await McpCatalog.CreateAsync(
            CatalogSeed.AddDefaultAsync,
            services => services.AddSingleton<IInterceptor>(interceptor));

        var result = await CallAsync(catalog);
        var error = AssertError(result, code);
        var text = Text(result);

        Assert.Null(result.StructuredContent);
        Assert.Null(error.GetProperty("details").GetString());
        Assert.DoesNotContain("db.internal", text);
        Assert.DoesNotContain(secret, text);
        Assert.DoesNotContain("database locked", text);
        Assert.DoesNotContain("disk failure", text);
    }

    [Fact]
    public async Task Cancellation_is_propagated_instead_of_mapped_to_tool_error()
    {
        using var cancellation = new CancellationTokenSource();
        var interceptor = new CancellingQueryInterceptor(cancellation);
        await using var catalog = await McpCatalog.CreateAsync(
            CatalogSeed.AddDefaultAsync,
            services => services.AddSingleton<IInterceptor>(interceptor));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CallAsync(catalog, cancellationToken: cancellation.Token));
        Assert.True(interceptor.ObservedCancellableToken);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public async Task Limit_out_of_range_returns_invalid_argument(int limit)
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddDefaultAsync);

        var result = await CallAsync(catalog, new Dictionary<string, object?> { ["limit"] = limit });
        var error = AssertError(result, McpErrorCode.InvalidArgument);

        Assert.Equal("limit", error.GetProperty("details")[0].GetProperty("path").GetString());
    }

    [Fact]
    public async Task Foreign_cursor_returns_invalid_cursor()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var search = await catalog.Server.Client.CallToolAsync(
            McpToolNames.SearchTables,
            new Dictionary<string, object?>
            {
                ["query"] = "lot",
                ["limit"] = 1,
            });
        var foreign = Success(search).GetProperty("nextCursor").GetString();

        var result = await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["cursor"] = foreign });

        AssertError(result, McpErrorCode.InvalidCursor);
    }

    [Fact]
    public async Task Empty_catalog_returns_empty_page()
    {
        await using var catalog = await McpCatalog.CreateAsync();

        var payload = Success(await CallAsync(catalog));

        Assert.Empty(payload.GetProperty("items").EnumerateArray());
        Assert.Equal(0, payload.GetProperty("total").GetInt32());
        Assert.Equal(0, payload.GetProperty("returned").GetInt32());
        Assert.False(payload.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task Tool_is_annotated_read_only()
    {
        await using var catalog = await McpCatalog.CreateAsync();

        var tool = Assert.Single(
            await catalog.Server.Client.ListToolsAsync(),
            item => item.Name == McpToolNames.ListDatasources);

        Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.True(tool.ProtocolTool.Annotations?.IdempotentHint);
        Assert.False(tool.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(tool.ProtocolTool.Annotations?.OpenWorldHint);
        Assert.NotNull(tool.ProtocolTool.OutputSchema);
        Assert.Equal("Lister les sources du dictionnaire", tool.Title);
        var input = tool.ProtocolTool.InputSchema;
        var properties = input.GetProperty("properties");
        var limit = properties.GetProperty("limit");
        var cursor = properties.GetProperty("cursor");
        Assert.Equal("Nombre maximum de sources a renvoyer (1 a 200, 50 par defaut).",
            limit.GetProperty("description").GetString());
        Assert.Equal(1, limit.GetProperty("minimum").GetInt32());
        Assert.Equal(200, limit.GetProperty("maximum").GetInt32());
        Assert.Equal(50, limit.GetProperty("default").GetInt32());
        Assert.Contains("integer", JsonTypes(limit));
        Assert.Equal("Curseur nextCursor d'une page precedente.",
            cursor.GetProperty("description").GetString());
        Assert.Equal(1024, cursor.GetProperty("maxLength").GetInt32());
    }

    [Fact]
    public async Task Tool_schema_and_behavior_track_configured_limits()
    {
        await using var catalog = await McpCatalog.CreateAsync(
            db => CatalogSeed.AddSourcesAsync(db, 3),
            services => services.PostConfigure<McpLimitsOptions>(options =>
            {
                options.DatasourcesPageSizeDefault = 1;
                options.DatasourcesPageSizeMax = 2;
            }));
        var tool = Assert.Single(
            await catalog.Server.Client.ListToolsAsync(),
            item => item.Name == McpToolNames.ListDatasources);
        var limit = tool.ProtocolTool.InputSchema
            .GetProperty("properties")
            .GetProperty("limit");

        Assert.Equal(1, limit.GetProperty("default").GetInt32());
        Assert.Equal(2, limit.GetProperty("maximum").GetInt32());
        Assert.Equal(1, Success(await CallAsync(catalog)).GetProperty("returned").GetInt32());
        AssertError(
            await CallAsync(catalog, new Dictionary<string, object?> { ["limit"] = 3 }),
            McpErrorCode.InvalidArgument);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(500)]
    public async Task Mcp_options_accept_configured_boundaries(int boundary)
    {
        await using var catalog = await McpCatalog.CreateAsync(
            configure: services => services.PostConfigure<McpLimitsOptions>(options =>
            {
                options.DatasourcesPageSizeDefault = boundary;
                options.DatasourcesPageSizeMax = boundary;
                options.DatasourceSchemaNamesMax = boundary;
            }));
        var tool = Assert.Single(
            await catalog.Server.Client.ListToolsAsync(),
            item => item.Name == McpToolNames.ListDatasources);
        var limit = tool.ProtocolTool.InputSchema
            .GetProperty("properties")
            .GetProperty("limit");

        Assert.Equal(boundary, limit.GetProperty("default").GetInt32());
        Assert.Equal(boundary, limit.GetProperty("maximum").GetInt32());
        Assert.Equal(boundary, Success(await CallAsync(catalog)).GetProperty("limit").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(501)]
    public void Mcp_options_reject_values_outside_configured_boundaries(int boundary)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddDataDicoMcpServer();
        services.PostConfigure<McpLimitsOptions>(options =>
        {
            options.DatasourcesPageSizeDefault = 1;
            options.DatasourcesPageSizeMax = boundary;
            options.DatasourceSchemaNamesMax = boundary;
        });
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<McpLimitsOptions>>().Value);
    }

    [Fact]
    public async Task Successful_call_logs_duration_and_item_count_without_arguments()
    {
        var logs = new LogSink();
        await using var catalog = await McpCatalog.CreateAsync(
            CatalogSeed.AddDefaultAsync,
            services => services.AddSingleton<ILoggerProvider>(logs));

        Success(await CallAsync(catalog));

        Assert.Contains("L'outil MCP a reussi en", logs.All);
        Assert.Contains("ms avec 3 elements", logs.All);
        Assert.DoesNotContain("db.internal", logs.All);
        Assert.DoesNotContain(CatalogSeed.CrmKey, logs.All);
        Assert.DoesNotContain("Base commerciale : clients, commandes", logs.All);
    }

    private static async Task<CallToolResult> CallAsync(
        McpCatalog catalog,
        IReadOnlyDictionary<string, object?>? arguments = null,
        CancellationToken cancellationToken = default) =>
        await catalog.Server.Client.CallToolAsync(
            McpToolNames.ListDatasources,
            arguments ?? new Dictionary<string, object?>(),
            cancellationToken: cancellationToken);

    private static JsonElement Success(CallToolResult result)
    {
        Assert.False(result.IsError, Text(result));
        Assert.NotNull(result.StructuredContent);
        return result.StructuredContent!.Value;
    }

    private static JsonElement AssertError(CallToolResult result, string code)
    {
        Assert.True(result.IsError);
        Assert.Null(result.StructuredContent);
        using var document = JsonDocument.Parse(Text(result));
        var error = document.RootElement.GetProperty("error").Clone();
        Assert.Equal(code, error.GetProperty("code").GetString());
        return error;
    }

    private static string Text(CallToolResult result) =>
        Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;

    private static IEnumerable<string> JsonTypes(JsonElement schema)
    {
        var type = schema.GetProperty("type");
        return type.ValueKind == JsonValueKind.Array
            ? type.EnumerateArray().Select(item => item.GetString()!)
            : [type.GetString()!];
    }

    private static Task AddSchemasAsync(CatalogDbContext db, int count)
    {
        var now = new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero);
        var source = new Source
        {
            Key = CatalogSeed.CrmKey,
            DisplayName = "Schemas",
            Engine = "mysql",
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Sources.Add(source);
        for (var index = 0; index < count; index++)
            db.CatalogObjects.Add(new CatalogObject
            {
                SourceId = source.Id,
                Schema = $"schema-{index:D2}",
                Name = $"object-{index:D2}",
                Kind = "table",
                Status = CatalogStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
            });
        return Task.CompletedTask;
    }

    private static Task AddOrdinalSourcesAsync(CatalogDbContext db)
    {
        var now = new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero);
        db.Sources.AddRange(
            OrdinalSource("\uE000", "z1"),
            OrdinalSource("\U00010000", "z2"),
            OrdinalSource("Equal", "\uE000"),
            OrdinalSource("Equal", "\U00010000"));
        return Task.CompletedTask;

        Source OrdinalSource(string displayName, string key) => new()
        {
            Key = key,
            DisplayName = displayName,
            Engine = "mysql",
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    private static async Task AddOneSourceAsync(string dataDir)
    {
        var database = new CatalogDatabase(dataDir);
        var builder = new DbContextOptionsBuilder<CatalogDbContext>();
        database.Configure(builder);
        await using var db = new CatalogDbContext(builder.Options);
        var now = DateTimeOffset.UtcNow;
        db.Sources.Add(new Source
        {
            Key = "concurrent-source",
            DisplayName = "Concurrente",
            Engine = "mysql",
            CreatedAt = now,
            UpdatedAt = now,
        });
        await db.SaveChangesAsync();
    }

    private static async Task<int> SourceCountAsync(string dataDir)
    {
        var database = new CatalogDatabase(dataDir);
        var builder = new DbContextOptionsBuilder<CatalogDbContext>();
        database.Configure(builder);
        await using var db = new CatalogDbContext(builder.Options);
        return await db.Sources.CountAsync();
    }

    private sealed class McpCatalog : IAsyncDisposable
    {
        private McpCatalog(string dataDir, McpInMemory server)
        {
            DataDir = dataDir;
            Server = server;
        }

        public string DataDir { get; }
        public McpInMemory Server { get; }

        public static async Task<McpCatalog> CreateAsync(
            Func<CatalogDbContext, Task>? seed = null,
            Action<IServiceCollection>? configure = null)
        {
            var dataDir = Directory.CreateTempSubdirectory("datadico-mcp-list-datasources-").FullName;
            await CatalogSeed.InitializeAsync(dataDir, seed);
            var server = await McpInMemory.CreateAsync(
                configureServices: services =>
                {
                    services.AddCatalog(dataDir);
                    configure?.Invoke(services);
                });
            return new McpCatalog(dataDir, server);
        }

        public async ValueTask DisposeAsync()
        {
            await Server.DisposeAsync();
            SqliteConnection.ClearAllPools();
            Directory.Delete(DataDir, true);
        }
    }

    private sealed class CommandRecorder : DbCommandInterceptor
    {
        public ConcurrentQueue<string> Commands { get; } = new();

        public override DbCommand CommandCreated(
            CommandEndEventData eventData,
            DbCommand result)
        {
            Commands.Enqueue(result.CommandText);
            return result;
        }
    }

    private sealed class TransactionRecorder : DbTransactionInterceptor
    {
        public int Started { get; private set; }
        public int Committed { get; private set; }

        public override ValueTask<DbTransaction> TransactionStartedAsync(
            DbConnection connection,
            TransactionEndEventData eventData,
            DbTransaction result,
            CancellationToken cancellationToken = default)
        {
            Started++;
            return base.TransactionStartedAsync(connection, eventData, result, cancellationToken);
        }

        public override Task TransactionCommittedAsync(
            DbTransaction transaction,
            TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            Committed++;
            return base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
        }
    }

    private sealed class QueryTransactionRecorder : DbCommandInterceptor
    {
        public ConcurrentQueue<DbTransaction?> Transactions { get; } = new();
        public IReadOnlyList<DbTransaction?> TransactionIds => Transactions.ToList();

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("SELECT", StringComparison.OrdinalIgnoreCase))
                Transactions.Enqueue(command.Transaction);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class AfterCountInterceptor : DbCommandInterceptor
    {
        public Func<Task>? AfterCount { get; set; }
        public bool Wrote { get; private set; }

        public override InterceptionResult DataReaderDisposing(
            DbCommand command,
            DataReaderDisposingEventData eventData,
            InterceptionResult result)
        {
            if (!Wrote
                && command.CommandText.Contains("COUNT(*)", StringComparison.OrdinalIgnoreCase)
                && AfterCount is not null)
            {
                AfterCount().GetAwaiter().GetResult();
                Wrote = true;
            }
            return base.DataReaderDisposing(command, eventData, result);
        }
    }

    private sealed class ThrowingQueryInterceptor(Exception exception) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default) =>
            throw exception;
    }

    private sealed class CancellingQueryInterceptor(
        CancellationTokenSource cancellation) : DbCommandInterceptor
    {
        public bool ObservedCancellableToken { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            ObservedCancellableToken |= cancellationToken.CanBeCanceled;
            cancellation.Cancel();
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EnvironmentCollection
{
    public const string Name = "List datasources environment isolation";
}
