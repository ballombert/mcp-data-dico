using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Import;

public class ResolveSourceTests
{
    [Fact]
    public async Task Create_from_document_is_browsable_and_not_configured()
    {
        await using var app = await TestApp.StartAsync();
        var result = await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"));
        var sourceId = result.GetProperty("sourceId").GetGuid();
        var source = await app.Client.GetFromJsonAsync<JsonElement>($"/api/sources/{sourceId}");
        Assert.Equal("not-configured", source.GetProperty("connectionStatus").GetString());
        Assert.Equal("ext-key", source.GetProperty("key").GetString());
        var search = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/search?sourceId={sourceId}");
        Assert.Equal(2, search.GetProperty("total").GetInt32());
        Assert.Equal(0, app.Introspector.Calls);
    }
}

public class ReimportTests
{
    [Fact]
    public async Task Homonyms_in_other_schema_and_source_are_untouched()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("src-a", "dd_sales", "dd_hr"));
        await app.ImportAsync(TestData.Snapshot("src-b", "dd_sales"));
        var before = app.Db(db => db.CatalogObjects.Where(o => o.Schema == "dd_hr" || o.Source!.Key == "src-b")
            .Select(o => o.Id + o.Status + o.UpdatedAt.ToString()).ToList());

        var changed = TestData.Document("src-a", ["dd_sales"], [TestData.Customer("dd_sales")]);
        changed.Objects![0].Columns!.Add(TestData.Col("extra", 4));
        await app.ImportAsync(changed);

        var after = app.Db(db => db.CatalogObjects.Where(o => o.Schema == "dd_hr" || o.Source!.Key == "src-b")
            .Select(o => o.Id + o.Status + o.UpdatedAt.ToString()).ToList());
        Assert.Equal(before, after);
        var search = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=customer");
        Assert.Equal(3, search.GetProperty("total").GetInt32());
        Assert.Equal(3, search.GetProperty("items").EnumerateArray().Select(i => (i.GetProperty("sourceId").GetGuid(), i.GetProperty("qualifiedName").GetString())).Distinct().Count());
    }

    [Fact]
    public async Task Undocumented_filter_lists_objects_without_human_annotation()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("k", "dd_sales"));
        var result = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?filter=undocumented");
        Assert.Equal(2, result.GetProperty("total").GetInt32());
        Assert.All(result.GetProperty("items").EnumerateArray(), x =>
            Assert.Equal("undocumented", x.GetProperty("descriptionStatus").GetString()));
    }
}
