using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Tests.Import;

public class PreviewImportTests
{
    [Fact]
    public async Task Preview_does_not_write_catalog()
    {
        await using var app = await TestApp.StartAsync();
        var before = app.CatalogFingerprint();
        var response = await app.PreviewFileAsync(TestData.Snapshot("ext-key", "dd_sales"), "create");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ready", body.GetProperty("status").GetString());
        Assert.Equal("create", body.GetProperty("target").GetProperty("match").GetString());
        Assert.Equal(2, body.GetProperty("diff").GetProperty("added").GetInt32());
        Assert.Equal(before, app.CatalogFingerprint());
    }

    [Fact]
    public async Task Unknown_key_requires_resolution_and_lists_candidates_of_same_engine()
    {
        await using var app = await TestApp.StartAsync();
        await app.CreateSourceAsync("Mysql A");
        await app.CreateSourceAsync("Mssql B", "sqlserver", configured: false);
        var body = await (await app.PreviewFileAsync(TestData.Snapshot("ext-key", "dd_sales"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("source-resolution-required", body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("previewId").ValueKind);
        var candidate = Assert.Single(body.GetProperty("candidates").EnumerateArray());
        Assert.Equal("Mysql A", candidate.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Same_display_name_never_matches_automatically()
    {
        await using var app = await TestApp.StartAsync();
        await app.CreateSourceAsync("CRM");
        var body = await (await app.PreviewFileAsync(TestData.Snapshot("other-key", "dd_sales"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("source-resolution-required", body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Associate_creates_alias_used_by_next_imports()
    {
        await using var app = await TestApp.StartAsync();
        var target = (await app.CreateSourceAsync()).GetProperty("id").GetGuid();
        await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"), "associate", target);
        Assert.Equal(1, app.Db(db => db.SourceAliases.Count(a => a.ExternalKey == "ext-key" && a.SourceId == target)));

        var body = await (await app.PreviewFileAsync(TestData.Snapshot("ext-key", "dd_sales"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("alias", body.GetProperty("target").GetProperty("match").GetString());
        Assert.Equal(target, body.GetProperty("target").GetProperty("sourceId").GetGuid());
    }

    [Fact]
    public async Task Engine_mismatch_is_refused()
    {
        await using var app = await TestApp.StartAsync();
        var target = (await app.CreateSourceAsync("SQL", "sqlserver", configured: false)).GetProperty("id").GetGuid();
        var response = await app.PreviewFileAsync(TestData.Snapshot("ext-key", "dd_sales"), "associate", target);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("engine-mismatch", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Invalid_json_is_rejected()
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.PreviewBytesAsync(Encoding.UTF8.GetBytes("{ pas du json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("invalid-document", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Invalid_document_reports_all_issues_with_paths()
    {
        await using var app = await TestApp.StartAsync();
        var doc = TestData.Snapshot("k", "dd_sales");
        doc.FormatVersion = "2.0";
        doc.Objects!.Add(TestData.Customer("dd_sales"));
        doc.Objects.Add(TestData.Customer("other"));
        var response = await app.PreviewFileAsync(doc, "create");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var codes = problem.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("code").GetString()).ToList();
        Assert.Contains("unsupported-format-version", codes);
        Assert.Contains("duplicate-object", codes);
        Assert.Contains("object-outside-scope", codes);
    }

    [Theory]
    [InlineData("objects", "objects[2]")]
    [InlineData("objects[0].columns", "objects[0].columns[3]")]
    [InlineData("objects[0].primaryKey.columns", "objects[0].primaryKey.columns[1]")]
    [InlineData("objects[0].uniqueConstraints", "objects[0].uniqueConstraints[0]")]
    [InlineData("objects[1].foreignKeys", "objects[1].foreignKeys[1]")]
    [InlineData("objects[1].foreignKeys[0].referencedColumns", "objects[1].foreignKeys[0].referencedColumns[1]")]
    [InlineData("objects[0].indexes", "objects[0].indexes[1]")]
    [InlineData("objects[0].indexes[0].columns", "objects[0].indexes[0].columns[1]")]
    public async Task Null_items_are_reported_instead_of_crashing(string arrayPath, string expectedPath)
    {
        await using var app = await TestApp.StartAsync();
        var root = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.SerializeToUtf8Bytes(TestData.Snapshot("k", "dd_sales"), SnapshotJson.Options))!;
        System.Text.Json.Nodes.JsonNode node = root;
        foreach (var part in arrayPath.Split('.'))
        {
            var name = part.Split('[')[0];
            node = node[name] ??= new System.Text.Json.Nodes.JsonArray();
            if (part.Contains('[')) node = node[int.Parse(part.Split('[', ']')[1])]!;
        }
        node.AsArray().Add(null);
        var response = await app.PreviewBytesAsync(Encoding.UTF8.GetBytes(root.ToJsonString()), "create");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid-document", problem.GetProperty("code").GetString());
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(),
            e => e.GetProperty("path").GetString() == expectedPath && e.GetProperty("code").GetString() == "invalid-value");
    }

    [Fact]
    public async Task Too_large_file_returns_413()
    {
        await using var app = await TestApp.StartAsync(configure: s =>
            Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton(s, new SnapshotLimits { MaxImportBytes = 100 }));
        var response = await app.PreviewFileAsync(TestData.Snapshot("k", "dd_sales"), "create");
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Contains("file-too-large", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cancelled_preview_cannot_be_applied()
    {
        await using var app = await TestApp.StartAsync();
        var body = await (await app.PreviewFileAsync(TestData.Snapshot("k", "dd_sales"), "create")).Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("previewId").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.DeleteAsync($"/api/imports/{id}")).StatusCode);
        var apply = await app.Client.PostAsync($"/api/imports/{id}/apply", null);
        Assert.Equal(HttpStatusCode.NotFound, apply.StatusCode);
        Assert.Equal(0, app.Db(db => db.Sources.Count()));
    }
}

public class ApplyImportTests
{
    [Fact]
    public async Task First_import_creates_source_and_objects()
    {
        await using var app = await TestApp.StartAsync();
        var result = await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales", "dd_hr"));
        Assert.Equal("applied", result.GetProperty("result").GetString());
        Assert.Equal(4, result.GetProperty("counts").GetProperty("added").GetInt32());
        Assert.Equal(1, app.Db(db => db.Sources.Count(s => s.Key == "ext-key")));
        Assert.Equal(4, app.Db(db => db.CatalogObjects.Count()));
        Assert.Equal(12, app.Db(db => db.CatalogColumns.Count()));
    }

    [Fact]
    public async Task Reimport_is_idempotent()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"));
        var before = app.CatalogFingerprint();
        var result = await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"));
        Assert.Equal("no-changes", result.GetProperty("result").GetString());
        Assert.Equal(before, app.CatalogFingerprint());
    }

    [Fact]
    public async Task Changes_are_applied_retired_and_reactivated_preserving_ids()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"));
        var customerId = app.Db(db => db.CatalogObjects.Single(o => o.Name == "customer").Id);

        var v2 = TestData.Snapshot("ext-key", "dd_sales");
        v2.Objects!.RemoveAll(o => o.Name == "orders");
        v2.Objects[0].Columns!.Add(TestData.Col("phone", 4, "varchar", true));
        v2.Objects[0].Columns!.RemoveAll(c => c.Name == "name");
        var r2 = await app.ImportAsync(v2);
        Assert.Equal(1, r2.GetProperty("counts").GetProperty("modified").GetInt32());
        Assert.Equal(1, r2.GetProperty("counts").GetProperty("retired").GetInt32());
        app.Db(db =>
        {
            var customer = db.CatalogObjects.Include(o => o.Columns).Single(o => o.Name == "customer");
            Assert.Equal(customerId, customer.Id);
            Assert.Equal(CatalogStatus.Retired, customer.Columns.Single(c => c.Name == "name").Status);
            Assert.Equal(CatalogStatus.Active, customer.Columns.Single(c => c.Name == "phone").Status);
            Assert.Equal(CatalogStatus.Retired, db.CatalogObjects.Single(o => o.Name == "orders").Status);
            return 0;
        });

        var r3 = await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"));
        Assert.Equal(1, r3.GetProperty("counts").GetProperty("reactivated").GetInt32());
        Assert.Equal(CatalogStatus.Active, app.Db(db => db.CatalogObjects.Single(o => o.Name == "orders").Status));
        Assert.Equal(CatalogStatus.Active, app.Db(db => db.CatalogColumns.Single(c => c.Name == "name").Status));
    }

    [Fact]
    public async Task Incomplete_snapshot_never_retires()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"));
        var partial = TestData.Document("ext-key", ["dd_sales"], [TestData.Customer("dd_sales")], complete: false);
        var preview = await (await app.PreviewFileAsync(partial)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("incomplete-snapshot-no-retirement", preview.GetProperty("warnings").ToString());
        Assert.Equal(0, preview.GetProperty("diff").GetProperty("retired").GetInt32());
        await app.ImportAsync(partial);
        Assert.Equal(0, app.Db(db => db.CatalogObjects.Count(o => o.Status == CatalogStatus.Retired)));
    }

    [Fact]
    public async Task Objects_outside_scope_are_untouched()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales", "dd_hr"));
        await app.ImportAsync(TestData.Document("ext-key", ["dd_sales"], [TestData.Customer("dd_sales")]));
        Assert.Equal(0, app.Db(db => db.CatalogObjects.Count(o => o.Schema == "dd_hr" && o.Status == CatalogStatus.Retired)));
        Assert.Equal(1, app.Db(db => db.CatalogObjects.Count(o => o.Schema == "dd_sales" && o.Status == CatalogStatus.Retired)));
    }

    [Fact]
    public async Task Human_description_is_preserved()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"));
        app.Db(db =>
        {
            db.Sources.Single().Description = "Description humaine";
            return db.SaveChanges();
        });
        var v2 = TestData.Snapshot("ext-key", "dd_sales");
        v2.Objects![0].Comment = "Nouveau commentaire natif";
        await app.ImportAsync(v2);
        Assert.Equal("Description humaine", app.Db(db => db.Sources.Single().Description));
    }

    [Fact]
    public async Task Stale_preview_returns_409()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"));
        var v2 = TestData.Snapshot("ext-key", "dd_sales");
        v2.Objects!.RemoveAt(1);
        var first = await (await app.PreviewFileAsync(v2)).Content.ReadFromJsonAsync<JsonElement>();
        var second = await (await app.PreviewFileAsync(TestData.Snapshot("ext-key", "dd_sales", "dd_hr"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True((await app.Client.PostAsync($"/api/imports/{second.GetProperty("previewId").GetString()}/apply", null)).IsSuccessStatusCode);
        var before = app.CatalogFingerprint();

        var stale = await app.Client.PostAsync($"/api/imports/{first.GetProperty("previewId").GetString()}/apply", null);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("preview-stale", await stale.Content.ReadAsStringAsync());
        Assert.Equal(before, app.CatalogFingerprint());
    }

    [Fact]
    public async Task Associate_preview_is_stale_when_key_was_created_meanwhile()
    {
        await using var app = await TestApp.StartAsync();
        var target = (await app.CreateSourceAsync()).GetProperty("id").GetGuid();
        var associate = await (await app.PreviewFileAsync(TestData.Snapshot("ext-key", "dd_sales"), "associate", target))
            .Content.ReadFromJsonAsync<JsonElement>();
        await app.ImportAsync(TestData.Snapshot("ext-key", "dd_sales"), "create");
        var before = app.CatalogFingerprint();

        var stale = await app.Client.PostAsync($"/api/imports/{associate.GetProperty("previewId").GetString()}/apply", null);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("preview-stale", await stale.Content.ReadAsStringAsync());
        Assert.Equal(before, app.CatalogFingerprint());
        Assert.Equal(0, app.Db(db => db.SourceAliases.Count()));
    }

    [Fact]
    public async Task Preview_can_only_be_applied_once()
    {
        await using var app = await TestApp.StartAsync();
        var preview = await (await app.PreviewFileAsync(TestData.Snapshot("k", "dd_sales"), "create")).Content.ReadFromJsonAsync<JsonElement>();
        var id = preview.GetProperty("previewId").GetString();
        Assert.True((await app.Client.PostAsync($"/api/imports/{id}/apply", null)).IsSuccessStatusCode);
        var again = await app.Client.PostAsync($"/api/imports/{id}/apply", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains("preview-already-applied", await again.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Concurrent_create_of_same_key_produces_one_source()
    {
        await using var app = await TestApp.StartAsync();
        var a = await (await app.PreviewFileAsync(TestData.Snapshot("k", "dd_sales"), "create")).Content.ReadFromJsonAsync<JsonElement>();
        var b = await (await app.PreviewFileAsync(TestData.Snapshot("k", "dd_sales"), "create")).Content.ReadFromJsonAsync<JsonElement>();
        var responses = await Task.WhenAll(
            app.Client.PostAsync($"/api/imports/{a.GetProperty("previewId").GetString()}/apply", null),
            app.Client.PostAsync($"/api/imports/{b.GetProperty("previewId").GetString()}/apply", null));
        Assert.Single(responses, r => r.IsSuccessStatusCode);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(1, app.Db(db => db.Sources.Count()));
    }
}
