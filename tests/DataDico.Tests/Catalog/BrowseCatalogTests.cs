using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Shared.Contract;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Catalog;

public class BrowseCatalogTests
{
    private static async Task<TestApp> SeededAsync()
    {
        var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales", "dd_hr"));
        return app;
    }

    [Fact]
    public async Task Search_finds_objects_by_name_and_comment()
    {
        await using var app = await SeededAsync();
        var byName = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=custom");
        Assert.Equal(2, byName.GetProperty("total").GetInt32());
        var byComment = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=CLIENTS&schema=dd_hr");
        var item = Assert.Single(byComment.GetProperty("items").EnumerateArray());
        Assert.Equal("dd_hr.customer", item.GetProperty("qualifiedName").GetString());
        Assert.Equal("Clients", item.GetProperty("summary").GetString());
        var byColumn = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=order_date");
        Assert.Equal(0, byColumn.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Like_wildcards_are_escaped()
    {
        await using var app = await TestApp.StartAsync();
        var doc = TestData.Document("k", ["s"], [TestData.Table("s", "a_b", TestData.Col("id", 1)), TestData.Table("s", "axb", TestData.Col("id", 1))]);
        await app.ImportAsync(doc);
        var result = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=a_b");
        Assert.Equal("a_b", Assert.Single(result.GetProperty("items").EnumerateArray()).GetProperty("name").GetString());
        var percent = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=%25");
        Assert.Equal(0, percent.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Search_ignores_unicode_case_but_not_accents()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Document("k", ["s"], [
            TestData.Table("s", "ÉLÈVE", TestData.Col("id", 1)),
            TestData.Table("s", "eleve", TestData.Col("id", 1))]));
        var result = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=%C3%A9l%C3%A8ve");
        Assert.Equal("ÉLÈVE", Assert.Single(result.GetProperty("items").EnumerateArray()).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Schema_text_filter_is_case_insensitive_and_literal_without_changing_exact_schema()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Document("k", ["École_1", "ecoleX1"], [
            TestData.Table("École_1", "a", TestData.Col("id", 1)),
            TestData.Table("ecoleX1", "b", TestData.Col("id", 1))]));
        var result = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?schemaContains=%C3%A9COLE_");
        Assert.Equal("École_1", Assert.Single(result.GetProperty("items").EnumerateArray()).GetProperty("schema").GetString());
        var exact = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?schema=cole");
        Assert.Equal(0, exact.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Paging_reports_total_without_silent_loss()
    {
        await using var app = await TestApp.StartAsync();
        var objects = Enumerable.Range(1, 30).Select(i => TestData.Table("s", $"t{i:00}", TestData.Col("id", 1))).ToList();
        await app.ImportAsync(TestData.Document("k", ["s"], objects));
        var names = new List<string>();
        for (var page = 1; page <= 4; page++)
        {
            var result = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/search?pageSize=8&page={page}");
            Assert.Equal(30, result.GetProperty("total").GetInt32());
            names.AddRange(result.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!));
        }
        Assert.Equal(30, names.Distinct().Count());
    }

    [Theory]
    [InlineData("pageSize=101")]
    [InlineData("page=0")]
    [InlineData("page=2147483647&pageSize=100")]
    [InlineData("kind=procedure")]
    [InlineData("filter=bad")]
    [InlineData("sort=unknown")]
    [InlineData("sort=object&direction=unknown")]
    [InlineData("direction=desc")]
    public async Task Invalid_parameters_return_400(string query)
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.Client.GetAsync($"/api/catalog/search?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("asc", new[] { "small", "equal_a", "equal_b", "large" })]
    [InlineData("desc", new[] { "large", "equal_a", "equal_b", "small" })]
    public async Task Sorts_filtered_results_before_pagination_with_stable_ties(string direction, string[] expected)
    {
        await using var app = await TestApp.StartAsync();
        var small = TestData.Table("s", "small", TestData.Col("id", 1));
        var equalA = TestData.Table("s", "equal_a", TestData.Col("id", 1), TestData.Col("c", 2));
        var equalB = TestData.Table("s", "equal_b", TestData.Col("id", 1), TestData.Col("c", 2));
        var large = TestData.Table("s", "large", Enumerable.Range(1, 10).Select(i => TestData.Col($"c{i}", i)).ToArray());
        var excluded = TestData.Table("other", "excluded", TestData.Col("id", 1));
        await app.ImportAsync(TestData.Document("k", ["s", "other"], [small, equalA, equalB, large, excluded]));

        var names = new List<string>();
        for (var page = 1; page <= 2; page++)
        {
            var result = await app.Client.GetFromJsonAsync<JsonElement>(
                $"/api/catalog/search?schema=s&sort=columns&direction={direction}&pageSize=2&page={page}");
            Assert.Equal(4, result.GetProperty("total").GetInt32());
            names.AddRange(result.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!));
        }
        Assert.Equal(expected, names);
    }

    [Fact]
    public async Task Retired_objects_are_hidden_unless_requested()
    {
        await using var app = await SeededAsync();
        await app.ImportAsync(TestData.Document("ext-key", ["dd_hr"], [TestData.Customer("dd_hr")]));
        var all = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?schema=dd_hr");
        Assert.Equal(1, all.GetProperty("total").GetInt32());
        var retired = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?filter=retired");
        Assert.Equal("orders", Assert.Single(retired.GetProperty("items").EnumerateArray()).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Object_detail_exposes_columns_keys_and_navigable_relations()
    {
        await using var app = await SeededAsync();
        var search = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=orders&schema=dd_sales");
        var ordersId = search.GetProperty("items")[0].GetProperty("id").GetInt64();
        var orders = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/objects/{ordersId}");
        Assert.Equal(3, orders.GetProperty("columns").GetArrayLength());
        Assert.Equal("id", orders.GetProperty("primaryKey").GetProperty("columns")[0].GetString());
        var fk = orders.GetProperty("foreignKeys")[0];
        var customerId = fk.GetProperty("referencedObjectId").GetInt64();

        var customer = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/objects/{customerId}");
        Assert.Equal("dd_sales.customer", customer.GetProperty("qualifiedName").GetString());
        var back = Assert.Single(customer.GetProperty("referencedBy").EnumerateArray());
        Assert.Equal(ordersId, back.GetProperty("objectId").GetInt64());
    }

    [Fact]
    public async Task Incoming_relations_are_found_for_names_escaped_in_json()
    {
        await using var app = await TestApp.StartAsync();
        var target = TestData.Table("dd_sales", "commandé", TestData.Col("id", 1));
        var line = TestData.Table("dd_sales", "ligne", TestData.Col("id", 1), TestData.Col("commande_id", 2));
        line.ForeignKeys = [new SnapshotForeignKey { Name = "fk_ligne_commande", Columns = ["commande_id"], ReferencedSchema = "dd_sales",
            ReferencedObject = "commandé", ReferencedColumns = ["id"], OnDelete = "NO ACTION", OnUpdate = "NO ACTION" }];
        await app.ImportAsync(TestData.Document("ext-key", ["dd_sales"], [target, line]));
        var targetId = app.Db(db => db.CatalogObjects.Single(o => o.Name == "commandé").Id);

        var detail = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/objects/{targetId}");
        var back = Assert.Single(detail.GetProperty("referencedBy").EnumerateArray());
        Assert.Equal("dd_sales.ligne", back.GetProperty("qualifiedName").GetString());
    }

    [Fact]
    public async Task Unknown_object_returns_404()
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.Client.GetAsync("/api/catalog/objects/999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("object-not-found", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Schemas_are_listed_with_counts()
    {
        await using var app = await SeededAsync();
        var schemas = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/schemas");
        Assert.Equal(2, schemas.GetArrayLength());
        Assert.All(schemas.EnumerateArray(), s => Assert.Equal(2, s.GetProperty("objectCount").GetInt32()));
    }
}
