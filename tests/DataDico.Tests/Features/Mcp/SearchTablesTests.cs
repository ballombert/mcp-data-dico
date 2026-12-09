using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DataDico.Features.Mcp.SearchTables;
using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Mcp;
using DataDico.Tests.Infrastructure;
using DataDico.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;

namespace DataDico.Tests.Features.Mcp;

[Collection(EnvironmentCollection.Name)]
public class SearchTablesTests
{
    [Fact]
    public async Task Handler_executes_translatable_search()
    {
        var dataDir = Directory.CreateTempSubdirectory("datadico-search-handler-").FullName;
        try
        {
            await CatalogSeed.InitializeAsync(dataDir, CatalogSeed.AddSearchAsync);
            var database = new CatalogDatabase(dataDir);
            var builder = new DbContextOptionsBuilder<CatalogDbContext>();
            database.Configure(builder);
            await using var db = new CatalogDbContext(builder.Options);
            var handler = new SearchTablesHandler(
                db,
                Options.Create(new McpLimitsOptions()),
                new McpCursorSigner(database));

            var result = await handler.SearchAsync(
                "commande", null, null, null, 20, null, CancellationToken.None);

            Assert.Equal(3, result.Total);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    [Fact]
    public async Task Finds_word_in_name_description_and_native_comment()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        var payload = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "commande" }));
        var items = Items(payload);

        Assert.Equal(3, payload.GetProperty("total").GetInt32());
        Assert.Equal(
            ["dd_ref.orders", "dd_sales.order_line", "dd_sales.orders"],
            items.Select(item => item.GetProperty("qualifiedName").GetString()));
        Assert.Contains(
            "description",
            items.Single(item => item.GetProperty("name").GetString() == "orders"
                                  && item.GetProperty("schema").GetString() == "dd_sales")
                .GetProperty("matchedIn").EnumerateArray().Select(value => value.GetString()));
        Assert.Contains(
            "nativeComment",
            items.Single(item => item.GetProperty("name").GetString() == "order_line")
                .GetProperty("matchedIn").EnumerateArray().Select(value => value.GetString()));
    }

    [Fact]
    public async Task Returns_qualified_names_and_summaries_without_columns()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        var result = await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "commande" });
        var payload = Success(result);
        var orders = Items(payload).Single(item =>
            item.GetProperty("qualifiedName").GetString() == "dd_sales.orders");

        Assert.Equal("Commandes clients", orders.GetProperty("summary").GetString());
        Assert.Equal("annotation", orders.GetProperty("summarySource").GetString());
        Assert.Equal(12, orders.GetProperty("columnCount").GetInt32());
        Assert.True(QualifiedName.TryParse(
            orders.GetProperty("qualifiedName").GetString(),
            out var schema,
            out var name));
        Assert.Equal("dd_sales", schema);
        Assert.Equal("orders", name);
        var json = payload.GetRawText();
        Assert.DoesNotContain("\"columns\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"foreignKeys\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"primaryKey\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Excludes_ignored_and_retired_objects()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        var payload = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "commande", ["limit"] = 50 }));
        var names = Items(payload).Select(item => item.GetProperty("name").GetString()).ToArray();

        Assert.DoesNotContain("old_orders", names);
        Assert.DoesNotContain("orders_tmp", names);
        Assert.Equal(3, payload.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Summary_prefers_annotation_then_native_and_is_truncated_explicitly()
    {
        await using var catalog = await McpCatalog.CreateAsync(async db =>
        {
            await CatalogSeed.AddSearchAsync(db);
            var orders = db.CatalogObjects.Local.Single(item =>
                item.Schema == "dd_sales" && item.Name == "orders");
            orders.Description = new string('a', 500);
        });

        var payload = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "order", ["schema"] = "dd_sales" }));
        var items = Items(payload);
        var ordersSummary = items.Single(item => item.GetProperty("name").GetString() == "orders");
        var native = items.Single(item => item.GetProperty("name").GetString() == "order_line");

        Assert.Equal(200, ordersSummary.GetProperty("summary").GetString()!.Length);
        Assert.True(ordersSummary.GetProperty("summaryTruncated").GetBoolean());
        Assert.Equal("annotation", ordersSummary.GetProperty("summarySource").GetString());
        Assert.Equal("Lignes de commande", native.GetProperty("summary").GetString());
        Assert.Equal("native", native.GetProperty("summarySource").GetString());
    }

    [Fact]
    public async Task Summary_does_not_split_a_utf16_surrogate_pair()
    {
        await using var catalog = await McpCatalog.CreateAsync(async db =>
        {
            await CatalogSeed.AddSearchAsync(db);
            var orders = db.CatalogObjects.Local.Single(item =>
                item.Schema == "dd_sales" && item.Name == "orders");
            orders.Description = new string('a', 199) + "\U0001F600" + "z";
        });

        var item = Items(Success(await CallAsync(
                catalog,
                new Dictionary<string, object?> { ["query"] = "order", ["schema"] = "dd_sales" })))
            .Single(item => item.GetProperty("name").GetString() == "orders");
        var summary = item.GetProperty("summary").GetString()!;

        Assert.Equal(199, summary.Length);
        Assert.False(char.IsHighSurrogate(summary[^1]));
        Assert.True(item.GetProperty("summaryTruncated").GetBoolean());
    }

    [Fact]
    public async Task Like_wildcards_in_query_are_escaped()
    {
        await using var catalog = await McpCatalog.CreateAsync(async db =>
        {
            await CatalogSeed.AddSearchAsync(db);
            var sourceId = db.Sources.Local.Single(source => source.Key == CatalogSeed.CrmKey).Id;
            db.CatalogObjects.AddRange(
                SearchObject(sourceId, "dd_symbols", "literal%percent"),
                SearchObject(sourceId, "dd_symbols", "literal\\backslash"));
        });

        var percent = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "%" }));
        Assert.Equal(["literal%percent"], Items(percent)
            .Select(item => item.GetProperty("name").GetString()!).ToArray());

        var underscore = Items(Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "_" })));
        Assert.NotEmpty(underscore);
        Assert.All(
            underscore,
            item => Assert.Contains("_", item.GetProperty("name").GetString()!, StringComparison.Ordinal));

        var backslash = Items(Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "\\" })));
        Assert.Equal(["literal\\backslash"], backslash
            .Select(item => item.GetProperty("name").GetString()!).ToArray());
    }

    [Fact]
    public async Task Multiple_words_must_all_match()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        var matched = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "orders ventes" }));
        Assert.Equal(["dd_sales.orders"], Items(matched)
            .Select(item => item.GetProperty("qualifiedName").GetString()!).ToArray());

        var noMatch = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "commande introuvable" }));
        Assert.Equal(0, noMatch.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Paging_returns_every_match_exactly_once()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var names = new List<string>();
        var pageSizes = new List<int>();
        string? cursor = null;

        do
        {
            var arguments = new Dictionary<string, object?>
            {
                ["query"] = "lot",
                ["limit"] = 50,
            };
            if (cursor is not null)
                arguments["cursor"] = cursor;
            var payload = Success(await CallAsync(catalog, arguments));
            pageSizes.Add(payload.GetProperty("returned").GetInt32());
            names.AddRange(Items(payload).Select(item => item.GetProperty("name").GetString()!));
            Assert.Equal(120, payload.GetProperty("total").GetInt32());
            cursor = payload.GetProperty("nextCursor").GetString();
            if (payload.GetProperty("hasMore").GetBoolean())
                Assert.NotNull(cursor);
            else
                Assert.Null(cursor);
        } while (cursor is not null);

        Assert.Equal([50, 50, 20], pageSizes);
        Assert.Equal(120, names.Count);
        Assert.Equal(120, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Pages_with_net_ordinal_order_at_each_key_level()
    {
        await using var catalog = await McpCatalog.CreateAsync(AddOrdinalObjectsAsync);
        var expected = new[]
        {
            ("Equal", "Equal", "\U00010000"),
            ("Equal", "Equal", "\uE000"),
            ("Equal", "\U00010000", "\U00010000"),
            ("Equal", "\uE000", "\U00010000"),
            ("\U00010000", "z", "\U00010000"),
            ("\uE000", "z", "\U00010000"),
        };
        var actual = new List<(string Schema, string Name, string Source)>();
        string? cursor = null;

        do
        {
            var arguments = new Dictionary<string, object?> { ["limit"] = 1 };
            if (cursor is not null)
                arguments["cursor"] = cursor;
            var payload = Success(await CallAsync(catalog, arguments));
            var item = Assert.Single(Items(payload));
            actual.Add((
                item.GetProperty("schema").GetString()!,
                item.GetProperty("name").GetString()!,
                item.GetProperty("datasource").GetString()!));
            cursor = payload.GetProperty("nextCursor").GetString();
        } while (cursor is not null);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task Cursor_at_maximum_catalog_lengths_is_reused_on_the_next_page()
    {
        string sourceKey = null!;
        await using var catalog = await McpCatalog.CreateAsync(async db =>
        {
            var escapedUnicode = "\n\u00e9\U0001F600";
            var key = new string('"', 100 - escapedUnicode.Length) + escapedUnicode;
            sourceKey = key;
            var source = new Source
            {
                Key = sourceKey,
                DisplayName = "Maximum cursor",
                Engine = "mysql",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            };
            var schema = new string('"', 300 - escapedUnicode.Length) + escapedUnicode;
            db.Sources.Add(source);
            db.CatalogObjects.AddRange(
                SearchObject(
                    source.Id,
                    schema,
                    new string('"', 300 - ("A" + escapedUnicode).Length) + "A" + escapedUnicode),
                SearchObject(
                    source.Id,
                    schema,
                    new string('"', 300 - ("B" + escapedUnicode).Length) + "B" + escapedUnicode));
            await Task.CompletedTask;
        });

        var arguments = new Dictionary<string, object?>
        {
            ["datasource"] = sourceKey,
            ["limit"] = 1,
        };
        var first = Success(await CallAsync(catalog, arguments));
        var cursor = first.GetProperty("nextCursor").GetString();

        Assert.True(first.GetProperty("hasMore").GetBoolean());
        Assert.NotNull(cursor);
        Assert.InRange(cursor!.Length, 1, McpCursor.MaxLength);
        arguments["cursor"] = cursor;

        var second = Success(await CallAsync(catalog, arguments));
        var firstItem = Assert.Single(Items(first));
        var secondItem = Assert.Single(Items(second));

        Assert.False(second.GetProperty("hasMore").GetBoolean());
        Assert.Null(second.GetProperty("nextCursor").GetString());
        Assert.Equal(2, first.GetProperty("total").GetInt32());
        Assert.Equal(2, second.GetProperty("total").GetInt32());
        Assert.NotEqual(
            firstItem.GetProperty("qualifiedName").GetString(),
            secondItem.GetProperty("qualifiedName").GetString());
    }

    [Fact]
    public async Task Changing_limit_between_pages_keeps_continuity()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var limits = new[] { 50, 7, 50 };
        var names = new List<string>();
        string? cursor = null;
        foreach (var limit in limits)
        {
            var arguments = new Dictionary<string, object?>
            {
                ["query"] = "lot",
                ["limit"] = limit,
            };
            if (cursor is not null)
                arguments["cursor"] = cursor;
            var payload = Success(await CallAsync(catalog, arguments));
            names.AddRange(Items(payload).Select(item => item.GetProperty("name").GetString()!));
            cursor = payload.GetProperty("nextCursor").GetString();
        }
        while (cursor is not null)
        {
            var payload = Success(await CallAsync(
                catalog,
                new Dictionary<string, object?>
                {
                    ["query"] = "lot",
                    ["limit"] = 50,
                    ["cursor"] = cursor,
                }));
            names.AddRange(Items(payload).Select(item => item.GetProperty("name").GetString()!));
            cursor = payload.GetProperty("nextCursor").GetString();
        }

        Assert.Equal(120, names.Count);
        Assert.Equal(120, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Cursor_from_other_filters_returns_invalid_cursor()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var cursor = Success(await CallAsync(
                catalog,
                new Dictionary<string, object?> { ["query"] = "lot", ["limit"] = 1 }))
            .GetProperty("nextCursor").GetString();

        var result = await CallAsync(
            catalog,
            new Dictionary<string, object?>
            {
                ["query"] = "autre",
                ["limit"] = 1,
                ["cursor"] = cursor,
            });

        AssertError(result, McpErrorCode.InvalidCursor);
    }

    [Fact]
    public async Task Cursor_filters_with_newlines_do_not_collide()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var database = new CatalogDatabase(catalog.DataDir);
        var builder = new DbContextOptionsBuilder<CatalogDbContext>();
        database.Configure(builder);
        await using (var db = new CatalogDbContext(builder.Options))
        {
            var objects = await db.CatalogObjects
                .Include(item => item.Source)
                .Where(item => item.Source.Key == CatalogSeed.CrmKey
                    && item.Schema == "dd_sales"
                    && item.Status == CatalogStatus.Active
                    && !item.IsIgnored)
                .Take(2)
                .ToListAsync();
            Assert.Equal(2, objects.Count);
            var firstSource = objects[0].Source;
            var secondSource = await db.Sources.SingleAsync(
                item => item.Key == CatalogSeed.ErpKey);
            firstSource.Key = "x\ns=y";
            secondSource.Key = "x";
            objects.ForEach(item => item.Schema = "z");
            await db.SaveChangesAsync();
        }

        var firstCursor = Success(await CallAsync(
                catalog,
                new Dictionary<string, object?>
                {
                    ["datasource"] = "x\ns=y",
                    ["schema"] = "z",
                    ["limit"] = 1,
                }))
            .GetProperty("nextCursor")
            .GetString();

        AssertError(
            await CallAsync(
                catalog,
                new Dictionary<string, object?>
                {
                    ["datasource"] = "x",
                    ["schema"] = "y\ns=z",
                    ["limit"] = 1,
                    ["cursor"] = firstCursor,
                }),
            McpErrorCode.InvalidCursor);
    }

    [Fact]
    public async Task Tampered_cursor_returns_invalid_cursor()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var cursor = Success(await CallAsync(
                catalog,
                new Dictionary<string, object?> { ["query"] = "lot", ["limit"] = 1 }))
            .GetProperty("nextCursor").GetString()!;
        var tampered = (cursor[0] == 'e' ? 'f' : 'e') + cursor[1..];

        AssertError(
            await CallAsync(
                catalog,
                new Dictionary<string, object?>
                {
                    ["query"] = "lot",
                    ["limit"] = 1,
                    ["cursor"] = tampered,
                }),
            McpErrorCode.InvalidCursor);
    }

    [Fact]
    public async Task Cursor_forged_from_public_hashes_and_json_is_rejected_by_both_tools()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var listCursor = Success(await catalog.Server.Client.CallToolAsync(
                McpToolNames.ListDatasources,
                new Dictionary<string, object?> { ["limit"] = 1 }))
            .GetProperty("nextCursor")
            .GetString();
        Assert.NotNull(listCursor);
        var searchCursor = Success(await CallAsync(
                catalog,
                new Dictionary<string, object?>
                {
                    ["query"] = "lot",
                    ["limit"] = 1,
                }))
            .GetProperty("nextCursor")
            .GetString();
        Assert.NotNull(searchCursor);

        var database = new CatalogDatabase(catalog.DataDir);
        var builder = new DbContextOptionsBuilder<CatalogDbContext>();
        database.Configure(builder);
        await using (var db = new CatalogDbContext(builder.Options))
        {
            var source = await db.Sources.AsNoTracking()
                .SingleAsync(item => item.Key == CatalogSeed.ErpKey);
            var forgedListCursor = ForgeCursor(
                listCursor!,
                McpCursor.HashFilters(string.Empty),
                [
                    source.Id.ToString("D"),
                    McpCursor.HashKey([source.DisplayName, source.Key]),
                ]);
            AssertError(
                await catalog.Server.Client.CallToolAsync(
                    McpToolNames.ListDatasources,
                    new Dictionary<string, object?>
                    {
                        ["limit"] = 1,
                        ["cursor"] = forgedListCursor,
                    }),
                McpErrorCode.InvalidCursor);

            var item = await db.CatalogObjects.AsNoTracking()
                .Where(value => value.Name == "t_010")
                .Select(value => new
                {
                    value.Id,
                    value.Schema,
                    value.Name,
                    SourceKey = value.Source!.Key,
                })
                .SingleAsync();
            var forgedSearchCursor = ForgeCursor(
                searchCursor!,
                McpCursor.HashFilters(
                    $"q=lot\nd=\ns=\nk="),
                [
                    "1",
                    item.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    McpCursor.HashKey(["1", item.Schema, item.Name, item.SourceKey]),
                ]);
            AssertError(
                await CallAsync(
                    catalog,
                    new Dictionary<string, object?>
                    {
                        ["query"] = "lot",
                        ["limit"] = 1,
                        ["cursor"] = forgedSearchCursor,
                    }),
                McpErrorCode.InvalidCursor);
        }
    }

    [Fact]
    public async Task Object_added_during_paging_does_not_duplicate_or_skip_existing()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var names = new List<string>();
        var first = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "lot", ["limit"] = 50 }));
        names.AddRange(Items(first).Select(item => item.GetProperty("name").GetString()!));
        var cursor = first.GetProperty("nextCursor").GetString();

        await AddBulkObjectAsync(catalog.DataDir, "t_075_new");

        while (cursor is not null)
        {
            var payload = Success(await CallAsync(
                catalog,
                new Dictionary<string, object?>
                {
                    ["query"] = "lot",
                    ["limit"] = 50,
                    ["cursor"] = cursor,
                }));
            names.AddRange(Items(payload).Select(item => item.GetProperty("name").GetString()!));
            cursor = payload.GetProperty("nextCursor").GetString();
        }

        var initial = Enumerable.Range(0, 120).Select(index => $"t_{index:D3}").ToHashSet();
        Assert.All(initial, name => Assert.Contains(name, names));
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Same_parameters_yield_same_cursor()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var arguments = new Dictionary<string, object?>
        {
            ["query"] = "  lot  ",
            ["datasource"] = CatalogSeed.CrmKey,
            ["limit"] = 10,
        };

        var first = Success(await CallAsync(catalog, arguments)).GetProperty("nextCursor").GetString();
        var second = Success(await CallAsync(catalog, arguments)).GetProperty("nextCursor").GetString();

        Assert.NotNull(first);
        Assert.Equal(first, second);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    public async Task Limit_bounds(int limit)
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        var payload = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "lot", ["limit"] = limit }));

        Assert.Equal(limit, payload.GetProperty("limit").GetInt32());
        Assert.Equal(limit, payload.GetProperty("returned").GetInt32());
    }

    [Fact]
    public async Task Accepts_query_terms_and_schema_at_their_maximum_bounds()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = new string('a', 200) }));
        Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["query"] = "one two three four five" }));
        var payload = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?> { ["schema"] = new string('s', 300) }));

        Assert.Equal(0, payload.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task Limit_out_of_range_returns_invalid_argument(int limit)
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        var error = AssertError(
            await CallAsync(
                catalog,
                new Dictionary<string, object?> { ["limit"] = limit }),
            McpErrorCode.InvalidArgument);

        Assert.Equal("limit", error.GetProperty("details")[0].GetProperty("path").GetString());
    }

    [Fact]
    public async Task Query_of_201_chars_or_6_words_is_rejected()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        AssertError(
            await CallAsync(
                catalog,
                new Dictionary<string, object?> { ["query"] = new string('a', 201) }),
            McpErrorCode.InvalidArgument);
        var sixWords = AssertError(
            await CallAsync(
                catalog,
                new Dictionary<string, object?> { ["query"] = "one two three four five six" }),
            McpErrorCode.InvalidArgument);
        Assert.Equal("query", sixWords.GetProperty("details")[0].GetProperty("path").GetString());
    }

    [Fact]
    public async Task Collects_all_argument_errors()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var error = AssertError(
            await CallAsync(
                catalog,
                new Dictionary<string, object?>
                {
                    ["query"] = "one two three four five six",
                    ["schema"] = new string('a', 301),
                    ["kind"] = "materialized",
                    ["limit"] = 0,
                }),
            McpErrorCode.InvalidArgument);
        var paths = error.GetProperty("details").EnumerateArray()
            .Select(detail => detail.GetProperty("path").GetString()).ToArray();

        Assert.Contains("query", paths);
        Assert.Contains("schema", paths);
        Assert.Contains("kind", paths);
        Assert.Contains("limit", paths);
    }

    [Fact]
    public async Task Unknown_kind_is_rejected()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        AssertError(
            await CallAsync(
                catalog,
                new Dictionary<string, object?> { ["kind"] = "tableau" }),
            McpErrorCode.InvalidArgument);
    }

    [Fact]
    public async Task Unknown_datasource_returns_datasource_not_found()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        AssertError(
            await CallAsync(
                catalog,
                new Dictionary<string, object?> { ["datasource"] = "inconnue" }),
            McpErrorCode.DatasourceNotFound);
    }

    [Fact]
    public async Task Empty_query_lists_visible_objects_with_filters()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);

        var payload = Success(await CallAsync(
            catalog,
            new Dictionary<string, object?>
            {
                ["query"] = "   ",
                ["schema"] = "dd_sales",
                ["kind"] = "view",
            }));
        var item = Assert.Single(Items(payload));

        Assert.Equal("orders_view", item.GetProperty("name").GetString());
        Assert.Empty(item.GetProperty("matchedIn").EnumerateArray());
    }

    [Fact]
    public async Task Tool_schema_advertises_limits_and_read_only_annotations()
    {
        await using var catalog = await McpCatalog.CreateAsync(CatalogSeed.AddSearchAsync);
        var tool = Assert.Single(
            await catalog.Server.Client.ListToolsAsync(),
            item => item.Name == McpToolNames.SearchTables);
        var properties = tool.ProtocolTool.InputSchema.GetProperty("properties");

        Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.True(tool.ProtocolTool.Annotations?.IdempotentHint);
        Assert.False(tool.ProtocolTool.Annotations?.DestructiveHint);
        Assert.False(tool.ProtocolTool.Annotations?.OpenWorldHint);
        Assert.NotNull(tool.ProtocolTool.OutputSchema);
        Assert.Equal(200, properties.GetProperty("query").GetProperty("maxLength").GetInt32());
        Assert.Equal(300, properties.GetProperty("schema").GetProperty("maxLength").GetInt32());
        Assert.Equal(1024, properties.GetProperty("cursor").GetProperty("maxLength").GetInt32());
        Assert.Equal(20, properties.GetProperty("limit").GetProperty("default").GetInt32());
        Assert.Equal(50, properties.GetProperty("limit").GetProperty("maximum").GetInt32());
        Assert.Equal(
            QualifiedName.MaxLength,
            tool.ProtocolTool.OutputSchema.Value
                .GetProperty("properties")
                .GetProperty("items")
                .GetProperty("items")
                .GetProperty("properties")
                .GetProperty("qualifiedName")
                .GetProperty("maxLength")
                .GetInt32());
        Assert.Equal(["table", "view"], properties.GetProperty("kind").GetProperty("enum")
            .EnumerateArray().Select(value => value.GetString()!).ToArray());
    }

    [Fact]
    public async Task Maximum_qualified_names_from_search_are_accepted_by_get_context_contract()
    {
        await using var catalog = await McpCatalog.CreateAsync(async db =>
        {
            var source = new Source
            {
                Key = "maximum-names",
                DisplayName = "Maximum names",
                Engine = "mysql",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            };
            db.Sources.Add(source);
            var schema = new string('s', QualifiedName.MaxPartLength);
            var name = new string('n', QualifiedName.MaxPartLength);
            var quotedPart = new string('"', QualifiedName.MaxPartLength);
            db.CatalogObjects.AddRange(
                SearchObject(source.Id, schema, name),
                SearchObject(source.Id, quotedPart, quotedPart));
            await Task.CompletedTask;
        });

        var items = Items(Success(await CallAsync(catalog)));

        Assert.Equal(2, items.Count);
        Assert.All(items, item =>
        {
            var qualifiedName = item.GetProperty("qualifiedName").GetString();
            Assert.InRange(
                qualifiedName!.Length,
                1,
                new McpLimitsOptions().QualifiedNameMaxLength);
            Assert.True(QualifiedName.TryParse(
                qualifiedName,
                out var schema,
                out var name));
            Assert.Equal(qualifiedName, QualifiedName.Format(schema, name));
        });
        Assert.Contains(
            items,
            item => item.GetProperty("qualifiedName").GetString()!.Length == 1205);
        var maximum = items.Single(
            item => item.GetProperty("qualifiedName").GetString()!.Length == 1205)
            .GetProperty("qualifiedName").GetString()!;
        var context = await catalog.Server.Client.CallToolAsync(
            McpToolNames.GetTablesContext,
            new Dictionary<string, object?>
            {
                ["datasource"] = "maximum-names",
                ["tables"] = new[] { maximum },
            });
        Assert.False(context.IsError);
        Assert.NotNull(context.StructuredContent);
        Assert.Equal(maximum, context.StructuredContent!.Value
            .GetProperty("objects")[0].GetProperty("qualifiedName").GetString());
    }

    private static async Task<CallToolResult> CallAsync(
        McpCatalog catalog,
        IReadOnlyDictionary<string, object?>? arguments = null,
        CancellationToken cancellationToken = default) =>
        await catalog.Server.Client.CallToolAsync(
            McpToolNames.SearchTables,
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

    private static List<JsonElement> Items(JsonElement payload) =>
        payload.GetProperty("items").EnumerateArray().ToList();

    private static string Text(CallToolResult result) =>
        Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;

    private static CatalogObject SearchObject(
        Guid sourceId,
        string schema,
        string name) =>
        new()
        {
            SourceId = sourceId,
            Schema = schema,
            Name = name,
            Kind = "table",
            Status = CatalogStatus.Active,
            DescriptionStatus = DescriptionStatus.Undocumented,
            CreatedAt = new DateTimeOffset(2026, 12, 8, 5, 0, 0, TimeSpan.Zero),
            UpdatedAt = new DateTimeOffset(2026, 12, 8, 5, 0, 0, TimeSpan.Zero),
        };

    private static Task AddOrdinalObjectsAsync(CatalogDbContext db)
    {
        var now = new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero);
        var supplementary = new Source
        {
            Key = "\U00010000",
            DisplayName = "Supplementary",
            Engine = "mysql",
            CreatedAt = now,
            UpdatedAt = now,
        };
        var privateUse = new Source
        {
            Key = "\uE000",
            DisplayName = "Private use",
            Engine = "mysql",
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Sources.AddRange(supplementary, privateUse);
        db.CatalogObjects.AddRange(
            SearchObject(supplementary.Id, "Equal", "Equal"),
            SearchObject(privateUse.Id, "Equal", "Equal"),
            SearchObject(supplementary.Id, "Equal", "\U00010000"),
            SearchObject(supplementary.Id, "Equal", "\uE000"),
            SearchObject(supplementary.Id, "\U00010000", "z"),
            SearchObject(supplementary.Id, "\uE000", "z"));
        return Task.CompletedTask;
    }

    private static async Task AddBulkObjectAsync(string dataDir, string name)
    {
        var database = new CatalogDatabase(dataDir);
        var builder = new DbContextOptionsBuilder<CatalogDbContext>();
        database.Configure(builder);
        await using var db = new CatalogDbContext(builder.Options);
        var sourceId = await db.Sources
            .Where(source => source.Key == CatalogSeed.CrmKey)
            .Select(source => source.Id)
            .SingleAsync();
        db.CatalogObjects.Add(new CatalogObject
        {
            SourceId = sourceId,
            Schema = "dd_bulk",
            Name = name,
            Kind = "table",
            Status = CatalogStatus.Active,
            Description = "lot",
            DescriptionStatus = DescriptionStatus.Documented,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    private static string ForgeCursor(
        string legitimateCursor,
        string filtersHash,
        IReadOnlyList<string> key)
    {
        var separator = legitimateCursor.IndexOf('.');
        var document = JsonNode.Parse(FromBase64Url(legitimateCursor[..separator]))!.AsObject();
        document["f"] = filtersHash;
        document["k"] = JsonSerializer.SerializeToNode(key);
        var payload = JsonSerializer.SerializeToUtf8Bytes(document);
        return $"{Base64Url(payload)}.{Base64Url(SHA256.HashData(payload))}";
    }

    private static string Base64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static byte[] FromBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 += (value.Length % 4) switch
        {
            2 => "==",
            3 => "=",
            _ => "",
        };
        return Convert.FromBase64String(base64);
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
            var dataDir = Directory.CreateTempSubdirectory("datadico-mcp-search-tables-").FullName;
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
}
