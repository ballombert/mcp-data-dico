using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Tests.Import;

public class ResolveConflictsTests
{
    [Fact]
    public async Task Preview_shows_local_and_incoming_with_keep_local_default()
    {
        await using var app = await StartWithLocalAsync("Local");
        var preview = await PreviewAsync(app, Enriched("Import"));
        Assert.Equal("keep-local", preview.GetProperty("annotations").GetProperty("items")[0].GetProperty("choice").GetString());
        Assert.Equal("Local", preview.GetProperty("annotations").GetProperty("items")[0]
            .GetProperty("local").GetProperty("description").GetString());
    }

    [Fact]
    public async Task Apply_without_resolution_keeps_local()
    {
        await using var app = await StartWithLocalAsync("Local");
        var preview = await PreviewAsync(app, Enriched("Import"));
        var apply = await app.Client.PostAsync($"/api/imports/{Id(preview)}/apply", null);
        Assert.True(apply.IsSuccessStatusCode);
        Assert.Equal("Local", app.Db(db => db.CatalogColumns.First(c => c.Name == "id").Description));
    }

    [Fact]
    public async Task Non_description_annotations_are_kept_without_explicit_replacement()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("k", "s"));
        app.Db(db =>
        {
            var o = db.CatalogObjects.Include(x => x.Columns).Single(x => x.Name == "orders");
            o.Domain = "Local-domain";
            o.IsIgnored = true;
            var c = o.Columns.Single(x => x.Name == "id");
            c.IsSensitive = true;
            c.EnumValues = [new DataDico.Shared.Catalog.Annotations.EnumValue("L", "Local")];
            db.SaveChanges(); return 0;
        });
        var doc = TestData.Snapshot("k", "s");
        Enrich(doc);
        var incomingObject = doc.Objects!.Single(o => o.Name == "orders");
        incomingObject.Annotation = new ObjectAnnotation
            { DescriptionStatus = "undocumented", Domain = "Incoming-domain", IsIgnored = false };
        incomingObject.Columns!.Single(c => c.Name == "id").Annotation = new ColumnAnnotation
        {
            DescriptionStatus = "undocumented", IsSensitive = false,
            EnumValues = [new() { Value = "I", Label = "Incoming" }],
        };

        var preview = await PreviewAsync(app, doc);
        Assert.Equal(2, preview.GetProperty("annotations").GetProperty("conflicts").GetInt32());
        var apply = await app.Client.PostAsync($"/api/imports/{Id(preview)}/apply", null);
        Assert.True(apply.IsSuccessStatusCode);
        app.Db(db =>
        {
            var o = db.CatalogObjects.Include(x => x.Columns).Single(x => x.Name == "orders");
            Assert.Equal("Local-domain", o.Domain);
            Assert.True(o.IsIgnored);
            var c = o.Columns.Single(x => x.Name == "id");
            Assert.True(c.IsSensitive);
            Assert.Equal("Local", Assert.Single(c.EnumValues).Label);
            return 0;
        });
    }

    [Fact]
    public async Task Only_explicitly_replaced_items_are_applied()
    {
        await using var app = await StartWithLocalAsync("Local");
        app.Db(db =>
        {
            foreach (var c in db.CatalogColumns.Where(c => new[] { "id", "email", "name" }.Contains(c.Name)))
            {
                c.DescriptionStatus = "documented"; c.Description = "Local-" + c.Name;
            }
            db.SaveChanges(); return 0;
        });
        var doc = Enriched("Import");
        var columns = doc.Objects![0].Columns!;
        foreach (var c in columns) c.Annotation = Annotation("Import-" + c.Name);
        var preview = await PreviewAsync(app, doc);
        var conflictId = preview.GetProperty("annotations").GetProperty("items").EnumerateArray()
            .First(x => x.GetProperty("target").GetProperty("column").GetString() == "email")
            .GetProperty("id").GetString();
        var resolved = await app.Client.PutAsJsonAsync($"/api/imports/{Id(preview)}/resolutions",
            new { items = new[] { new { id = conflictId, choice = "replace" } } });
        Assert.True(resolved.IsSuccessStatusCode);
        var apply = await app.Client.PostAsJsonAsync($"/api/imports/{Id(preview)}/apply",
            new { previewVersion = (await resolved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("previewVersion").GetInt32() });
        Assert.True(apply.IsSuccessStatusCode);
        Assert.Equal("Import-email", app.Db(db => db.CatalogColumns.Single(c => c.Name == "email" && c.ObjectId == 1).Description));
        Assert.Equal("Local-id", app.Db(db => db.CatalogColumns.Single(c => c.Name == "id" && c.ObjectId == 1).Description));
    }

    [Fact]
    public async Task Concurrent_annotation_edit_makes_apply_stale()
    {
        await using var app = await StartWithLocalAsync("Local");
        var preview = await PreviewAsync(app, Enriched("Import"));
        app.Db(db =>
        {
            var c = db.CatalogColumns.First(x => x.Name == "id");
            c.Description = "Concurrent"; c.AnnotationVersion++; db.SaveChanges(); return 0;
        });
        var apply = await app.Client.PostAsync($"/api/imports/{Id(preview)}/apply", null);
        Assert.Equal(HttpStatusCode.Conflict, apply.StatusCode);
        var body = await apply.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("preview-stale", body.GetProperty("code").GetString());
        Assert.Equal("annotation-changed", body.GetProperty("reason").GetString());
        Assert.Equal("Concurrent", app.Db(db => db.CatalogColumns.First(x => x.Name == "id").Description));
    }

    [Fact]
    public async Task Outdated_preview_version_returns_preview_changed()
    {
        await using var app = await StartWithLocalAsync("Local");
        var preview = await PreviewAsync(app, Enriched("Import"));
        var id = preview.GetProperty("annotations").GetProperty("items")[0].GetProperty("id").GetString();
        await app.Client.PutAsJsonAsync($"/api/imports/{Id(preview)}/resolutions",
            new { items = new[] { new { id, choice = "replace" } } });
        var apply = await app.Client.PostAsJsonAsync($"/api/imports/{Id(preview)}/apply", new { previewVersion = 1 });
        Assert.Equal(HttpStatusCode.Conflict, apply.StatusCode);
        Assert.Equal("preview-changed", (await apply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Stale_resolution_version_does_not_replace_newer_choices()
    {
        await using var app = await StartWithLocalAsync("Local");
        var preview = await PreviewAsync(app, Enriched("Import"));
        var version = preview.GetProperty("previewVersion").GetInt64();
        var first = await app.Client.PutAsJsonAsync($"/api/imports/{Id(preview)}/resolutions",
            new { previewVersion = version, all = "replace" });
        Assert.True(first.IsSuccessStatusCode);
        var stale = await app.Client.PutAsJsonAsync($"/api/imports/{Id(preview)}/resolutions",
            new { previewVersion = version, all = "keep-local" });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var page = await app.Client.GetFromJsonAsync<JsonElement>($"/api/imports/{Id(preview)}/conflicts");
        Assert.Equal("replace", page.GetProperty("items")[0].GetProperty("choice").GetString());
    }

    [Fact]
    public async Task Relation_conflict_by_key_can_be_replaced()
    {
        await using var app = await StartWithLocalAsync("Local");
        app.Db(db =>
        {
            var from = db.CatalogObjects.Include(o => o.Columns).Single(o => o.Name == "orders");
            var to = db.CatalogObjects.Include(o => o.Columns).Single(o => o.Name == "customer");
            db.BusinessRelations.Add(new BusinessRelationEntity
            {
                Key = "relation", SourceId = from.SourceId, FromObjectId = from.Id, ToObjectId = to.Id,
                Name = "local", Description = "locale", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
                ColumnPairs = [new() { Ordinal = 1, FromColumnId = from.Columns.Single(c => c.Name == "customer_id").Id,
                    ToColumnId = to.Columns.Single(c => c.Name == "id").Id }],
            });
            db.SaveChanges(); return 0;
        });
        var doc = Enriched("Import", columns: false);
        doc.Relations = [IncomingRelation("relation", "importe")];
        var preview = await PreviewAsync(app, doc);
        var id = preview.GetProperty("relations").GetProperty("items")[0].GetProperty("id").GetString();
        var resolve = await app.Client.PutAsJsonAsync($"/api/imports/{Id(preview)}/resolutions",
            new { items = new[] { new { id, choice = "replace" } } });
        var version = (await resolve.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("previewVersion").GetInt32();
        var apply = await app.Client.PostAsJsonAsync($"/api/imports/{Id(preview)}/apply", new { previewVersion = version });
        Assert.True(apply.IsSuccessStatusCode, await apply.Content.ReadAsStringAsync());
        Assert.Equal("importe", app.Db(db => db.BusinessRelations.Single().Description));
    }

    [Fact]
    public async Task Unknown_item_id_returns_400()
    {
        await using var app = await StartWithLocalAsync("Local");
        var preview = await PreviewAsync(app, Enriched("Import"));
        var response = await app.Client.PutAsJsonAsync($"/api/imports/{Id(preview)}/resolutions",
            new { items = new[] { new { id = "unknown", choice = "replace" } } });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("unknown-conflict-item", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Conflicts_are_paged_without_loss()
    {
        await using var app = await TestApp.StartAsync();
        var initial = TestData.Document("k", ["s"], [TestData.Table("s", "wide",
            Enumerable.Range(1, 600).Select(i => TestData.Col("c" + i, i)).ToArray())]);
        await app.ImportAsync(initial);
        app.Db(db =>
        {
            var columns = db.CatalogColumns.ToList();
            foreach (var c in columns) { c.DescriptionStatus = "documented"; c.Description = "Local"; }
            db.SaveChanges(); return 0;
        });
        var doc = TestData.Clone(initial);
        Enrich(doc);
        foreach (var c in doc.Objects![0].Columns!) c.Annotation = Annotation("Import");
        var preview = await PreviewAsync(app, doc);
        var first = await app.Client.GetFromJsonAsync<JsonElement>($"/api/imports/{Id(preview)}/conflicts?page=1&pageSize=500");
        var second = await app.Client.GetFromJsonAsync<JsonElement>($"/api/imports/{Id(preview)}/conflicts?page=2&pageSize=500");
        Assert.Equal(600, first.GetProperty("total").GetInt32());
        Assert.Equal(500, first.GetProperty("items").GetArrayLength());
        Assert.Equal(100, second.GetProperty("items").GetArrayLength());
        Assert.Empty(first.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetString())
            .Intersect(second.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetString())));
    }

    [Fact]
    public async Task Conflicts_filter_and_sort_globally_before_pagination()
    {
        await using var app = await StartWithLocalAsync("Local");
        app.Db(db =>
        {
            foreach (var column in db.CatalogColumns.Where(c => c.ObjectId == 1))
            {
                column.DescriptionStatus = "documented";
                column.Description = "Local-" + column.Name;
            }
            db.SaveChanges();
            return 0;
        });
        var doc = Enriched("Import");
        foreach (var column in doc.Objects![0].Columns!)
            column.Annotation = Annotation("Import-" + column.Name);
        var preview = await PreviewAsync(app, doc);
        var id = Id(preview);

        var firstResponse = await app.Client.GetAsync(
            $"/api/imports/{id}/conflicts?target=CUSTOMER&sort=target&direction=asc&page=1&pageSize=1");
        var first = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
        var second = await app.Client.GetFromJsonAsync<JsonElement>(
            $"/api/imports/{id}/conflicts?target=customer&sort=target&direction=asc&page=2&pageSize=1");
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(3, first.GetProperty("total").GetInt32());
        Assert.Equal(1, first.GetProperty("items").GetArrayLength());
        Assert.Equal(1, second.GetProperty("items").GetArrayLength());
        Assert.NotEqual(first.GetProperty("items")[0].GetProperty("id").GetString(),
            second.GetProperty("items")[0].GetProperty("id").GetString());

        var literalWildcard = await app.Client.GetFromJsonAsync<JsonElement>(
            $"/api/imports/{id}/conflicts?target=%25");
        Assert.Equal(0, literalWildcard.GetProperty("total").GetInt32());
        var accentIsDistinct = await app.Client.GetFromJsonAsync<JsonElement>(
            $"/api/imports/{id}/conflicts?target=CUST%C3%93MER");
        Assert.Equal(0, accentIsDistinct.GetProperty("total").GetInt32());
        var invalidSort = await app.Client.GetAsync($"/api/imports/{id}/conflicts?sort=unknown");
        Assert.Equal(HttpStatusCode.BadRequest, invalidSort.StatusCode);
        var overflow = await app.Client.GetAsync($"/api/imports/{id}/conflicts?page=2147483647&pageSize=500");
        Assert.Equal(HttpStatusCode.BadRequest, overflow.StatusCode);
    }

    private static async Task<TestApp> StartWithLocalAsync(string description)
    {
        var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("k", "s"));
        app.Db(db =>
        {
            var c = db.CatalogColumns.First(x => x.Name == "id");
            c.DescriptionStatus = "documented"; c.Description = description; db.SaveChanges(); return 0;
        });
        return app;
    }

    private static async Task<JsonElement> PreviewAsync(TestApp app, SnapshotDocument document)
    {
        var response = await app.PreviewFileAsync(document, "associate", app.Db(db => db.Sources.Single().Id));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.IsSuccessStatusCode, body.ToString());
        return body;
    }

    private static SnapshotDocument Enriched(string description, bool columns = true)
    {
        var doc = TestData.Snapshot("k", "s");
        Enrich(doc);
        doc.Source!.Annotation = Annotation(description);
        if (columns)
            doc.Objects![0].Columns![0].Annotation = Annotation(description);
        return doc;
    }

    private static void Enrich(SnapshotDocument doc)
    {
        doc.FormatVersion = "1.1"; doc.Kind = SnapshotDocument.EnrichedDictionaryKind;
        doc.ExtractedAt = null; doc.ExportedAt = DateTimeOffset.UtcNow; doc.Relations = [];
        foreach (var o in doc.Objects!) { o.Status = "active"; foreach (var c in o.Columns!) c.Status = "active"; }
    }

    private static ColumnAnnotation Annotation(string description) =>
        new() { DescriptionStatus = "documented", Description = description, EnumValues = [] };

    private static DictionaryRelation IncomingRelation(string key, string description) => new()
    {
        Key = key, Description = description, Name = "importe",
        From = new() { Schema = "s", Name = "orders" }, To = new() { Schema = "s", Name = "customer" },
        ColumnPairs = [new() { From = "customer_id", To = "id" }],
    };

    private static string Id(JsonElement preview) => preview.GetProperty("previewId").GetString()!;
}
