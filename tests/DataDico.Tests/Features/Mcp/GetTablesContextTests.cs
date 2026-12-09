using System.Data.Common;
using System.Text.Json;
using DataDico.Features.Mcp.GetTablesContext;
using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;
using DataDico.Shared.Mcp;
using DataDico.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;

namespace DataDico.Tests.Features.Mcp;

[Collection(EnvironmentCollection.Name)]
public class GetTablesContextTests
{
    [Fact]
    public async Task Returns_columns_types_descriptions_enum_values_and_sensitivity()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var payload = Success(await CallAsync(catalog, "dd_sales.order_line"));
        var line = Assert.Single(Objects(payload));
        var status = line.GetProperty("columns").EnumerateArray()
            .Single(item => item.GetProperty("name").GetString() == "status");

        Assert.Equal("char", status.GetProperty("dataType").GetString());
        Assert.Equal("char(1)", status.GetProperty("nativeType").GetString());
        Assert.Equal("Etat de la ligne", status.GetProperty("description").GetString());
        Assert.Equal(["N", "X"], status.GetProperty("enumValues").EnumerateArray()
            .Select(item => item.GetProperty("value").GetString()).ToArray());
        Assert.True(line.GetProperty("columns").EnumerateArray()
            .Single(item => item.GetProperty("name").GetString() == "customer_email")
            .GetProperty("isSensitive").GetBoolean());
    }

    [Fact]
    public async Task Composite_primary_key_and_fk_pairs_keep_order()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var line = Assert.Single(Objects(Success(await CallAsync(
            catalog, "dd_sales.order_line"))));

        Assert.Equal(["order_id", "line_no"], line.GetProperty("primaryKey")
            .GetProperty("columns").EnumerateArray().Select(item => item.GetString()).ToArray());
        var fk = Assert.Single(line.GetProperty("foreignKeys").EnumerateArray());
        Assert.Equal(["order_id"], fk.GetProperty("columns").EnumerateArray()
            .Select(item => item.GetString()).ToArray());
        Assert.Equal(["id"], fk.GetProperty("relatedColumns").EnumerateArray()
            .Select(item => item.GetString()).ToArray());
    }

    [Fact]
    public async Task Returns_only_requested_objects()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var payload = Success(await CallAsync(catalog, "dd_sales.orders", "dd_sales.order_line"));

        Assert.Equal(
            ["dd_sales.orders", "dd_sales.order_line"],
            Objects(payload).Select(item => item.GetProperty("qualifiedName").GetString()).ToArray());
        Assert.DoesNotContain("dd_ref.product", Objects(payload)
            .Select(item => item.GetProperty("qualifiedName").GetString()));
    }

    [Fact]
    public async Task Valid_business_relation_is_exposed_separately_from_fk()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var outgoing = Assert.Single(Objects(Success(await CallAsync(
            catalog, "dd_sales.order_line"))));
        var relation = Assert.Single(outgoing.GetProperty("businessRelations").EnumerateArray());

        Assert.Equal("outgoing", relation.GetProperty("direction").GetString());
        Assert.Equal("dd_ref.product", relation.GetProperty("relatedObject").GetString());
        Assert.Equal("fk_line_order", outgoing.GetProperty("foreignKeys")[0]
            .GetProperty("name").GetString());

        var incoming = Assert.Single(Objects(Success(await CallAsync(
            catalog, "dd_ref.product"))));
        Assert.Equal("incoming", Assert.Single(incoming.GetProperty("businessRelations")
            .EnumerateArray()).GetProperty("direction").GetString());
    }

    [Fact]
    public async Task Native_comment_and_annotation_are_separate()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var item = Assert.Single(Objects(Success(await CallAsync(catalog, "dd_sales.order_line"))));

        Assert.Equal("Lignes de commande", item.GetProperty("description").GetString());
        Assert.Equal("Lignes", item.GetProperty("nativeComment").GetString());
    }

    [Fact]
    public async Task Retired_columns_are_not_exposed()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var item = Assert.Single(Objects(Success(await CallAsync(catalog, "dd_sales.order_line"))));

        Assert.DoesNotContain("deleted_at", item.GetProperty("columns").EnumerateArray()
            .Select(column => column.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Unknown_ignored_retired_objects_are_reported_unavailable_without_context()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var payload = Success(await CallAsync(
            catalog, "dd_sales.unknown", "dd_sales.orders_tmp", "dd_sales.old_orders"));

        Assert.Empty(Objects(payload));
        Assert.Equal(
            ["not-found", "ignored", "retired"],
            payload.GetProperty("unavailable").EnumerateArray()
                .Select(item => item.GetProperty("reason").GetString()).ToArray());
    }

    [Fact]
    public async Task Case_mismatch_gives_suggestion_never_ignored_object()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var payload = Success(await CallAsync(
            catalog, "dd_sales.Orders", "dd_sales.ORDERS_TMP"));
        var unavailable = payload.GetProperty("unavailable").EnumerateArray().ToArray();

        Assert.Equal("dd_sales.orders", unavailable[0].GetProperty("suggestion").GetString());
        Assert.Equal(JsonValueKind.Null, unavailable[1].GetProperty("suggestion").ValueKind);
    }

    [Fact]
    public async Task Unqualified_name_is_invalid_name()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var payload = Success(await CallAsync(catalog, "orders"));

        Assert.Equal("invalid-name", Assert.Single(payload.GetProperty("unavailable")
            .EnumerateArray()).GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Orphaned_relation_is_omitted_and_counted()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var item = Assert.Single(Objects(Success(await CallAsync(catalog, "dd_sales.order_line"))));

        Assert.Equal(1, item.GetProperty("omittedRelations").GetProperty("orphaned").GetInt32());
        Assert.Single(item.GetProperty("businessRelations").EnumerateArray());
    }

    [Fact]
    public async Task Relation_to_ignored_object_is_omitted_and_counted()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var item = Assert.Single(Objects(Success(await CallAsync(catalog, "dd_sales.orders"))));

        Assert.Equal(1, item.GetProperty("omittedRelations")
            .GetProperty("relatedObjectUnavailable").GetInt32());
    }

    [Fact]
    public async Task Fk_to_ignored_target_is_marked_unavailable()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var audit = Assert.Single(Objects(Success(await CallAsync(catalog, "dd_sales.audit"))));
        var fk = Assert.Single(audit.GetProperty("foreignKeys").EnumerateArray());

        Assert.Equal("dd_sales.orders_tmp", fk.GetProperty("relatedObject").GetString());
        Assert.False(fk.GetProperty("relatedAvailable").GetBoolean());
        Assert.Equal("ignored", fk.GetProperty("relatedUnavailableReason").GetString());
    }

    [Fact]
    public async Task Incoming_fk_from_ignored_object_is_hidden()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var item = Assert.Single(Objects(Success(await CallAsync(catalog, "dd_sales.orders"))));

        Assert.Single(item.GetProperty("referencedBy").EnumerateArray());
        Assert.DoesNotContain("dd_sales.audit",
            item.GetProperty("referencedBy").EnumerateArray()
                .Select(value => value.GetProperty("fromObject").GetString()));
    }

    [Fact]
    public async Task Eleven_tables_return_request_too_large()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var eleven = Enumerable.Range(0, 11).Select(index => $"dd_bulk.big_{index:D2}").ToArray();
        AssertError(await CallAsync(catalog, eleven), McpErrorCode.RequestTooLarge);

        Success(await CallAsync(catalog, eleven[..10]));
        Success(await CallAsync(catalog, [.. eleven[..10], eleven[0]]));
    }

    [Fact]
    public async Task Wide_object_columns_are_truncated_explicitly()
    {
        await using var catalog = await McpCatalog.CreateAsync(
            AddContextAsync,
            services => services.PostConfigure<McpLimitsOptions>(
                limits => limits.ContextMaxResponseBytes = 1_048_576));
        var item = Assert.Single(Objects(Success(await CallAsync(catalog, "dd_bulk.wide"))));

        Assert.Equal(600, item.GetProperty("columnCount").GetInt32());
        Assert.Equal(500, item.GetProperty("columns").GetArrayLength());
        Assert.True(item.GetProperty("columnsTruncated").GetBoolean());
    }

    [Fact]
    public async Task Enum_values_over_100_are_truncated_explicitly()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var item = Assert.Single(Objects(Success(await CallAsync(catalog, "dd_sales.enum_many"))));
        var column = Assert.Single(item.GetProperty("columns").EnumerateArray());

        Assert.Equal(100, column.GetProperty("enumValues").GetArrayLength());
        Assert.True(column.GetProperty("enumValuesTruncated").GetBoolean());
    }

    [Fact]
    public async Task Indexes_are_null_unless_requested_and_keep_contract_shape()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var withoutIndexes = Assert.Single(Objects(Success(await CallAsync(
            catalog, "dd_sales.orders"))));
        Assert.Equal(JsonValueKind.Null, withoutIndexes.GetProperty("indexes").ValueKind);

        var withIndexes = Assert.Single(Objects(Success(await CallWithIndexesAsync(
            catalog, "dd_sales.orders"))));
        var index = Assert.Single(withIndexes.GetProperty("indexes").EnumerateArray());
        Assert.Equal("ix_orders_y", index.GetProperty("name").GetString());
        Assert.True(index.GetProperty("isUnique").GetBoolean());
        Assert.Equal("btree", index.GetProperty("type").GetString());
        var column = Assert.Single(index.GetProperty("columns").EnumerateArray());
        Assert.Equal("y", column.GetProperty("name").GetString());
        Assert.True(column.GetProperty("isDescending").GetBoolean());
    }

    [Fact]
    public async Task Incoming_fk_and_relation_limits_are_explicitly_truncated()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddIncomingLimitsAsync);
        var payload = Success(await CallAsync(catalog, "dd_sales.orders"));
        var item = Assert.Single(Objects(payload));

        Assert.Equal(50, item.GetProperty("referencedBy").GetArrayLength());
        Assert.True(item.GetProperty("referencedByTruncated").GetBoolean());
        Assert.Equal(50, item.GetProperty("businessRelations").GetArrayLength());
        Assert.True(item.GetProperty("businessRelationsTruncated").GetBoolean());
        Assert.True(payload.GetProperty("truncated").GetBoolean());
    }

    [Fact]
    public async Task Outgoing_fk_reasons_distinguish_missing_and_retired_targets()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var item = Assert.Single(Objects(Success(await CallAsync(catalog, "dd_sales.fk_reasons"))));
        var foreignKeys = item.GetProperty("foreignKeys").EnumerateArray().ToArray();

        Assert.Equal("not-in-catalog",
            foreignKeys.Single(key => key.GetProperty("name").GetString() == "fk_missing")
                .GetProperty("relatedUnavailableReason").GetString());
        Assert.Equal("retired",
            foreignKeys.Single(key => key.GetProperty("name").GetString() == "fk_retired")
                .GetProperty("relatedUnavailableReason").GetString());
    }

    [Fact]
    public async Task Response_size_limit_moves_objects_to_not_returned()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var names = Enumerable.Range(0, 10).Select(index => $"dd_bulk.big_{index:D2}").ToArray();
        var result = await CallAsync(catalog, names);
        var payload = Success(result);

        Assert.True(result.StructuredContent!.Value.GetRawText().Length <= 131_072
            || System.Text.Encoding.UTF8.GetByteCount(
                result.StructuredContent!.Value.GetRawText()) <= 131_072);
        Assert.Equal(4, payload.GetProperty("objects").GetArrayLength());
        Assert.Equal(6, payload.GetProperty("notReturned").GetArrayLength());
        Assert.True(payload.GetProperty("truncated").GetBoolean());
        Assert.Equal(
            names,
            Objects(payload).Concat(payload.GetProperty("notReturned").EnumerateArray())
                .Select(item => item.GetProperty("qualifiedName").GetString()).ToArray());
    }

    [Fact]
    public async Task Unknown_datasource_returns_datasource_not_found()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        AssertError(await CallAsync(
                catalog,
                ["dd_sales.orders"],
                "00000000-0000-0000-0000-000000000000"),
            McpErrorCode.DatasourceNotFound);
    }

    [Fact]
    public async Task Empty_tables_returns_invalid_argument()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        AssertError(await CallAsync(catalog, []), McpErrorCode.InvalidArgument);
    }

    [Fact]
    public async Task No_connection_field_or_secret_in_response()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddContextAsync);
        var payload = Success(await CallAsync(catalog, "dd_sales.order_line"));
        var json = payload.GetRawText();

        Assert.DoesNotContain("db.internal", json, StringComparison.Ordinal);
        Assert.DoesNotContain("CRM_PWD", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"host\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"username\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reads_use_a_single_read_transaction()
    {
        var counter = new TransactionCounter();
        await using var catalog = await McpCatalog.CreateAsync(
            AddContextAsync,
            services => services.AddSingleton<IInterceptor>(counter));

        Success(await CallAsync(catalog, "dd_sales.order_line", "dd_ref.product"));

        Assert.Equal(1, counter.Begins);
    }

    private static async Task AddContextAsync(CatalogDbContext db)
    {
        var now = new DateTimeOffset(2026, 12, 8, 8, 0, 0, TimeSpan.Zero);
        var source = new Source
        {
            Key = CatalogSeed.CrmKey,
            DisplayName = "CRM",
            Engine = "mysql",
            Host = "db.internal",
            Username = "crm_ro",
            SecretRef = "CRM_PWD",
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Sources.Add(source);
        var orders = Object(source.Id, "dd_sales", "orders", now);
        orders.PrimaryKeyJson = Key("PRIMARY", ["id"]);
        orders.IndexesJson = SnapshotJson.ToCanonical(new List<SnapshotIndex>
        {
            new()
            {
                Name = "ix_orders_y",
                IsUnique = true,
                Type = "btree",
                Columns = [new SnapshotIndexColumn { Name = "y", IsDescending = true }],
            },
        });
        orders.Columns.Add(Column("id", 1));
        orders.Columns.Add(Column("y", 2));
        var line = Object(source.Id, "dd_sales", "order_line", now);
        line.Description = "Lignes de commande";
        line.DescriptionStatus = DescriptionStatus.Documented;
        line.NativeComment = "Lignes";
        line.Columns.AddRange(
        [
            Column("order_id", 1),
            Column("line_no", 2),
            Column("status", 3, "char", "char(1)",
                description: "Etat de la ligne",
                enumValues: [new EnumValue("N", "Nouvelle"), new EnumValue("X", "Annulee")]),
            Column("customer_email", 4, sensitive: true),
            Column("sku", 5),
            Column("x", 6),
            Column("deleted_at", 7, status: CatalogStatus.Retired),
        ]);
        line.PrimaryKeyJson = Key("PRIMARY", ["order_id", "line_no"]);
        line.ForeignKeysJson = SnapshotJson.ToCanonical(new List<SnapshotForeignKey>
        {
            new()
            {
                Name = "fk_line_order",
                Columns = ["order_id"],
                ReferencedSchema = "dd_sales",
                ReferencedObject = "orders",
                ReferencedColumns = ["id"],
                OnDelete = "CASCADE",
                OnUpdate = "NO ACTION",
            },
        });
        var product = Object(source.Id, "dd_ref", "product", now);
        product.Columns.Add(Column("code", 1));
        var old = Object(source.Id, "dd_sales", "old_orders", now, CatalogStatus.Retired);
        old.Columns.Add(Column("id", 1));
        var ignored = Object(source.Id, "dd_sales", "orders_tmp", now, ignored: true);
        ignored.Columns.Add(Column("z", 1));
        var audit = Object(source.Id, "dd_sales", "audit", now);
        audit.Columns.Add(Column("id", 1));
        audit.ForeignKeysJson = SnapshotJson.ToCanonical(new List<SnapshotForeignKey>
        {
            new()
            {
                Name = "fk_audit_tmp",
                Columns = ["id"],
                ReferencedSchema = "dd_sales",
                ReferencedObject = "orders_tmp",
                ReferencedColumns = ["z"],
            },
        });
        var ignoredIncoming = Object(source.Id, "dd_sales", "ignored_incoming", now, ignored: true);
        ignoredIncoming.ForeignKeysJson = SnapshotJson.ToCanonical(new List<SnapshotForeignKey>
        {
            new()
            {
                Name = "fk_hidden",
                Columns = ["id"],
                ReferencedSchema = "dd_sales",
                ReferencedObject = "orders",
                ReferencedColumns = ["id"],
            },
        });
        var enumMany = Object(source.Id, "dd_sales", "enum_many", now);
        enumMany.Columns.Add(Column(
            "value",
            1,
            enumValues: Enumerable.Range(0, 101)
                .Select(index => new EnumValue(index.ToString(), $"Valeur {index}"))
                .ToList()));
        var fkReasons = Object(source.Id, "dd_sales", "fk_reasons", now);
        fkReasons.Columns.Add(Column("id", 1));
        fkReasons.ForeignKeysJson = SnapshotJson.ToCanonical(new List<SnapshotForeignKey>
        {
            new()
            {
                Name = "fk_missing",
                Columns = ["id"],
                ReferencedSchema = "dd_sales",
                ReferencedObject = "missing",
                ReferencedColumns = ["id"],
            },
            new()
            {
                Name = "fk_retired",
                Columns = ["id"],
                ReferencedSchema = "dd_sales",
                ReferencedObject = "old_orders",
                ReferencedColumns = ["id"],
            },
        });
        var wide = Object(source.Id, "dd_bulk", "wide", now);
        wide.Columns.AddRange(Enumerable.Range(1, 600).Select(index =>
            Column($"w{index:x}", index, "", "")));
        var big = Enumerable.Range(0, 10).Select(index =>
        {
            var item = Object(source.Id, "dd_bulk", $"big_{index:D2}", now);
            item.Description = new string((char)('a' + index), 28_000);
            item.DescriptionStatus = DescriptionStatus.Documented;
            return item;
        }).ToList();
        db.CatalogObjects.AddRange(
            orders, line, product, old, ignored, audit, ignoredIncoming, enumMany, fkReasons, wide);
        db.CatalogObjects.AddRange(big);
        await db.SaveChangesAsync();

        db.BusinessRelations.AddRange(
            Relation(source.Id, line, product,
                line.Columns.Single(c => c.Name == "sku"),
                product.Columns.Single(c => c.Name == "code"),
                RelationStatus.Valid,
                "relation-product"),
            Relation(source.Id, line, old,
                line.Columns.Single(c => c.Name == "x"),
                old.Columns.Single(c => c.Name == "id"),
                RelationStatus.Orphaned,
                "relation-old"),
            Relation(source.Id, orders, ignored,
                orders.Columns.Single(c => c.Name == "y"),
                ignored.Columns.Single(c => c.Name == "z"),
                RelationStatus.Valid,
                "relation-ignored"));
    }

    private static async Task AddIncomingLimitsAsync(CatalogDbContext db)
    {
        await AddContextAsync(db);
        var source = db.Sources.Local.Single(item => item.Key == CatalogSeed.CrmKey);
        var orders = db.CatalogObjects.Local.Single(item => item.Name == "orders");
        var now = DateTimeOffset.UtcNow;
        for (var index = 0; index < 51; index++)
        {
            var item = Object(source.Id, "dd_limit", $"incoming_{index:D2}", now);
            item.Columns.Add(Column("id", 1));
            item.ForeignKeysJson = SnapshotJson.ToCanonical(new List<SnapshotForeignKey>
            {
                new()
                {
                    Name = $"fk_{index:D2}",
                    Columns = ["id"],
                    ReferencedSchema = orders.Schema,
                    ReferencedObject = orders.Name,
                    ReferencedColumns = ["id"],
                },
            });
            db.CatalogObjects.Add(item);
            await db.SaveChangesAsync();
            db.BusinessRelations.Add(Relation(
                source.Id,
                item,
                orders,
                item.Columns.Single(),
                orders.Columns.First(),
                RelationStatus.Valid,
                $"relation-incoming-{index:D2}"));
        }
    }

    private static BusinessRelationEntity Relation(
        Guid sourceId,
        CatalogObject from,
        CatalogObject to,
        CatalogColumn fromColumn,
        CatalogColumn toColumn,
        string status,
        string key)
    {
        var relation = new BusinessRelationEntity
        {
            Key = key,
            SourceId = sourceId,
            FromObjectId = from.Id,
            ToObjectId = to.Id,
            Description = $"Relation {key}",
            Status = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        relation.ColumnPairs.Add(new BusinessRelationColumnEntity
        {
            Ordinal = 1,
            FromColumnId = fromColumn.Id,
            ToColumnId = toColumn.Id,
        });
        relation.UpdateSignature();
        return relation;
    }

    private static CatalogObject Object(
        Guid sourceId,
        string schema,
        string name,
        DateTimeOffset now,
        string status = CatalogStatus.Active,
        bool ignored = false) =>
        new()
        {
            SourceId = sourceId,
            Schema = schema,
            Name = name,
            Kind = "table",
            Status = status,
            IsIgnored = ignored,
            CreatedAt = now,
            UpdatedAt = now,
        };

    private static CatalogColumn Column(
        string name,
        int ordinal,
        string dataType = "int",
        string nativeType = "int",
        string? description = null,
        List<EnumValue>? enumValues = null,
        bool sensitive = false,
        string status = CatalogStatus.Active)
    {
        var column = new CatalogColumn
        {
            Name = name,
            Ordinal = ordinal,
            DataType = dataType,
            NativeType = nativeType,
            IsNullable = false,
            Status = status,
            Description = description,
            DescriptionStatus = description is null
                ? DescriptionStatus.Undocumented
                : DescriptionStatus.Documented,
            IsSensitive = sensitive,
        };
        column.EnumValues = enumValues ?? [];
        return column;
    }

    private static string Key(string name, List<string> columns) =>
        SnapshotJson.ToCanonical(new SnapshotKey { Name = name, Columns = columns });

    private static async Task<CallToolResult> CallAsync(
        McpCatalog catalog,
        params string[] tables) =>
        await CallAsync(catalog, tables, CatalogSeed.CrmKey);

    private static Task<CallToolResult> CallAsync(
        McpCatalog catalog,
        string[] tables,
        string datasource) =>
        catalog.Server.Client.CallToolAsync(
            McpToolNames.GetTablesContext,
            new Dictionary<string, object?>
            {
                ["datasource"] = datasource,
                ["tables"] = tables,
            }).AsTask();

    private static Task<CallToolResult> CallWithIndexesAsync(
        McpCatalog catalog,
        params string[] tables) =>
        catalog.Server.Client.CallToolAsync(
            McpToolNames.GetTablesContext,
            new Dictionary<string, object?>
            {
                ["datasource"] = CatalogSeed.CrmKey,
                ["tables"] = tables,
                ["includeIndexes"] = true,
            }).AsTask();

    private static List<JsonElement> Objects(JsonElement payload) =>
        payload.GetProperty("objects").EnumerateArray().ToList();

    private static JsonElement Success(CallToolResult result)
    {
        Assert.False(result.IsError);
        Assert.NotNull(result.StructuredContent);
        return result.StructuredContent!.Value;
    }

    private static JsonElement AssertError(CallToolResult result, string code)
    {
        Assert.True(result.IsError);
        using var document = JsonDocument.Parse(
            Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        var error = document.RootElement.GetProperty("error").Clone();
        Assert.Equal(code, error.GetProperty("code").GetString());
        return error;
    }

    private sealed class McpCatalog : IAsyncDisposable
    {
        private readonly string _dataDir;
        private McpCatalog(string dataDir, McpInMemory server)
        {
            _dataDir = dataDir;
            Server = server;
        }

        public McpInMemory Server { get; }

        public static async Task<McpCatalog> CreateAsync(
            Func<CatalogDbContext, Task> seed,
            Action<IServiceCollection>? configure = null)
        {
            var dataDir = Directory.CreateTempSubdirectory("datadico-mcp-context-").FullName;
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
            Directory.Delete(_dataDir, true);
        }
    }

    private sealed class TransactionCounter : DbTransactionInterceptor
    {
        public int Begins { get; private set; }

        public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            Begins++;
            return base.TransactionStartingAsync(
                connection, eventData, result, cancellationToken);
        }
    }
}
