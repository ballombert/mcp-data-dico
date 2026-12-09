using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Tests.Features.Sync;

public class RenameMappingTests
{
    [Fact]
    public async Task Similar_objects_are_listed_as_retired_and_added_not_renamed()
    {
        await using var app = await TestApp.StartAsync();
        var v1 = TestData.Document("k", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(v1);
        var v2 = Renamed(v1);

        var preview = await Preview(app, v2);
        Assert.Equal(1, preview.GetProperty("diff").GetProperty("retired").GetInt32());
        Assert.Equal(1, preview.GetProperty("diff").GetProperty("added").GetInt32());
        Assert.DoesNotContain(preview.GetProperty("diff").GetProperty("items").EnumerateArray(),
            i => i.GetProperty("change").GetString() == "renamed");

        var result = await app.ImportAsync(v2);
        Assert.Equal(2, app.Db(db => db.CatalogObjects.Count()));
        Assert.Equal(1, result.GetProperty("counts").GetProperty("added").GetInt32());
        Assert.Equal(1, result.GetProperty("counts").GetProperty("retired").GetInt32());
    }

    [Fact]
    public async Task Confirmed_mapping_keeps_object_id_annotations_and_relations()
    {
        await using var app = await TestApp.StartAsync();
        var v1 = TestData.Document("k", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(v1);
        var identities = app.Db(db =>
        {
            var obj = db.CatalogObjects.Include(o => o.Columns).Single();
            obj.DescriptionStatus = "documented"; obj.Description = "Client"; obj.Domain = "Ventes"; obj.IsIgnored = true;
            obj.AnnotationVersion = 7; obj.Columns.Single(c => c.Name == "email").DescriptionStatus = "documented";
            obj.Columns.Single(c => c.Name == "email").Description = "Courriel"; obj.Columns.Single(c => c.Name == "email").AnnotationVersion = 9;
            var relation = new BusinessRelationEntity
            {
                Id = Guid.NewGuid(), Key = Guid.NewGuid().ToString("N"), SourceId = obj.SourceId,
                FromObjectId = obj.Id, ToObjectId = obj.Id, Description = "self", Status = RelationStatus.Valid,
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            };
            relation.ColumnPairs =
            [
                new() { RelationId = relation.Id, Ordinal = 1, FromColumnId = obj.Columns.Single(c => c.Name == "id").Id,
                    ToColumnId = obj.Columns.Single(c => c.Name == "id").Id },
            ];
            db.BusinessRelations.Add(relation);
            db.SaveChanges();
            return new { obj.Id, ColumnId = obj.Columns.Single(c => c.Name == "email").Id };
        });

        var preview = await Preview(app, Renamed(v1));
        var mapped = await Rename(app, preview, identities.Id, "sales", "customer_v2");
        var item = Assert.Single(mapped.GetProperty("diff").GetProperty("items").EnumerateArray());
        Assert.Equal("renamed", item.GetProperty("change").GetString());
        Assert.Equal(identities.Id, item.GetProperty("objectId").GetInt64());
        var changes = await app.Client.GetFromJsonAsync<JsonElement>(
            $"/api/imports/{preview.GetProperty("previewId").GetString()}/changes?change=renamed");
        var paged = Assert.Single(changes.GetProperty("items").EnumerateArray());
        Assert.Equal("customer", paged.GetProperty("from").GetProperty("name").GetString());
        Assert.Equal(item.GetProperty("columns").GetRawText(), paged.GetProperty("columns").GetRawText());
        var apply = await Apply(app, preview.GetProperty("previewId").GetString()!,
            mapped.GetProperty("previewVersion").GetInt64());

        Assert.Equal(1, apply.GetProperty("counts").GetProperty("renamed").GetInt32());
        app.Db(db =>
        {
            var objectRow = db.CatalogObjects.Include(o => o.Columns).Single();
            Assert.Equal(identities.Id, objectRow.Id);
            Assert.Equal("customer_v2", objectRow.Name);
            Assert.Equal("Client", objectRow.Description);
            Assert.Equal("Ventes", objectRow.Domain);
            Assert.True(objectRow.IsIgnored);
            Assert.Equal(7, objectRow.AnnotationVersion);
            var column = objectRow.Columns.Single(c => c.Name == "email");
            Assert.Equal(identities.ColumnId, column.Id);
            Assert.Equal("Courriel", column.Description);
            Assert.Equal(9, column.AnnotationVersion);
            Assert.Equal(RelationStatus.Valid, db.BusinessRelations.Single().Status);
            Assert.Equal(identities.Id, db.BusinessRelations.Single().FromObjectId);
            return 0;
        });
    }

    [Fact]
    public async Task Mapping_to_existing_identity_returns_rename_collision()
    {
        await using var app = await TestApp.StartAsync();
        var v1 = TestData.Document("k", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(v1);
        var sourceId = app.Db(db => db.CatalogObjects.Single().Id);
        var v2 = Renamed(v1);
        var preview = await Preview(app, v2);
        var response = await app.Client.PutAsJsonAsync($"/api/imports/{preview.GetProperty("previewId")}/renames",
            new { items = new[] { new { fromObjectId = sourceId, to = new { schema = "sales", name = "customer" } } } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("rename-collision", body.GetProperty("code").GetString());
        Assert.Contains(body.GetProperty("errors").EnumerateArray(), e => e.GetProperty("code").GetString() == "rename-target-exists");
        Assert.Equal(1, app.Db(db => db.CatalogObjects.Count()));
    }

    [Fact]
    public async Task Duplicate_target_returns_rename_collision_and_writes_nothing()
    {
        await using var app = await TestApp.StartAsync();
        var v1 = TestData.Document("k", ["sales"], [TestData.Customer("sales"), TestData.Orders("sales")]);
        await app.ImportAsync(v1);
        var ids = app.Db(db => db.CatalogObjects.Select(o => o.Id).ToList());
        var v2 = TestData.Clone(v1);
        v2.Objects![0].Name = "customer_v2";
        v2.Objects[1].Name = "orders_v2";
        v2.Objects[1].ForeignKeys![0].ReferencedObject = "customer_v2";
        var preview = await Preview(app, v2);
        var before = app.CatalogFingerprint();
        var response = await app.Client.PutAsJsonAsync($"/api/imports/{preview.GetProperty("previewId")}/renames",
            new { items = new[]
            {
                new { fromObjectId = ids[0], to = new { schema = "sales", name = "customer_v2" } },
                new { fromObjectId = ids[1], to = new { schema = "sales", name = "customer_v2" } },
            } });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").EnumerateArray(),
            e => e.GetProperty("code").GetString() == "rename-duplicate-target");
        Assert.Equal(before, app.CatalogFingerprint());
        Assert.Equal(1, preview.GetProperty("previewVersion").GetInt32());
    }

    [Fact]
    public async Task Retired_column_after_rename_orphans_relation()
    {
        await using var app = await TestApp.StartAsync();
        var v1 = TestData.Document("k", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(v1);
        var source = app.Db(db =>
        {
            var obj = db.CatalogObjects.Include(o => o.Columns).Single();
            var relation = new BusinessRelationEntity
            {
                Id = Guid.NewGuid(), Key = Guid.NewGuid().ToString("N"), SourceId = obj.SourceId,
                FromObjectId = obj.Id, ToObjectId = obj.Id, Description = "email", CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            };
            relation.ColumnPairs =
            [
                new() { Ordinal = 1, FromColumnId = obj.Columns.Single(c => c.Name == "email").Id,
                    ToColumnId = obj.Columns.Single(c => c.Name == "id").Id },
            ];
            db.BusinessRelations.Add(relation); db.SaveChanges();
            return obj.Id;
        });
        var v2 = Renamed(v1);
        v2.Objects![0].Columns!.RemoveAll(c => c.Name == "email");
        var preview = await Preview(app, v2);
        var mapped = await Rename(app, preview, source, "sales", "customer_v2");
        Assert.Equal(1, mapped.GetProperty("diff").GetProperty("relations").GetProperty("orphaned").GetInt32());
        await Apply(app, preview.GetProperty("previewId").GetString()!, mapped.GetProperty("previewVersion").GetInt64());
        Assert.Equal(RelationStatus.Orphaned, app.Db(db => db.BusinessRelations.Single().Status));
    }

    [Fact]
    public async Task Enriched_document_rejects_renames()
    {
        await using var app = await TestApp.StartAsync();
        var doc = TestData.Snapshot("k", "sales");
        doc.Kind = SnapshotDocument.EnrichedDictionaryKind;
        doc.FormatVersion = "1.1";
        doc.Relations = [];
        var previewResponse = await app.PreviewFileAsync(doc, "create");
        var preview = await previewResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(previewResponse.IsSuccessStatusCode, preview.ToString());
        var response = await app.Client.PutAsJsonAsync($"/api/imports/{preview.GetProperty("previewId")}/renames",
            new { items = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("rename-not-supported-for-kind", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task More_than_500_renames_are_rejected()
    {
        await using var app = await TestApp.StartAsync();
        var doc = TestData.Document("k", ["sales"], [TestData.Customer("sales")]);
        var previewResponse = await app.PreviewFileAsync(doc, "create");
        var preview = await previewResponse.Content.ReadFromJsonAsync<JsonElement>();
        var response = await app.Client.PutAsJsonAsync($"/api/imports/{preview.GetProperty("previewId")}/renames",
            new { items = Enumerable.Range(1, 501).Select(i =>
                new { fromObjectId = (long)i, to = new { schema = "sales", name = $"new_{i}" } }).ToArray() });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("too-many-renames", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Already_retired_object_can_be_mapped()
    {
        await using var app = await TestApp.StartAsync();
        var v1 = TestData.Document("k", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(v1);
        var empty = TestData.Document("k", ["sales"], []);
        await app.ImportAsync(empty);
        var id = app.Db(db => db.CatalogObjects.Single().Id);
        var preview = await Preview(app, Renamed(v1));
        await Rename(app, preview, id, "sales", "customer_v2");
        Assert.Equal(CatalogStatus.Retired, app.Db(db => db.CatalogObjects.Single().Status));
    }

    [Fact]
    public async Task Collision_after_preview_rolls_back_and_replay_is_rejected()
    {
        await using var app = await TestApp.StartAsync();
        var v1 = TestData.Document("k", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(v1);
        var source = app.Db(db => db.CatalogObjects.Include(o => o.Columns).Single().Id);
        var preview = await Preview(app, Renamed(v1));
        var mapped = await Rename(app, preview, source, "sales", "customer_v2");
        app.Db(db =>
        {
            var original = db.CatalogObjects.Single();
            var collision = new CatalogObject
            {
                SourceId = original.SourceId, Schema = "sales", Name = "customer_v2", Kind = "table",
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            };
            db.CatalogObjects.Add(collision); db.SaveChanges(); return 0;
        });
        var before = app.CatalogFingerprint();
        var apply = await app.Client.PostAsJsonAsync($"/api/imports/{preview.GetProperty("previewId")}/apply",
            new { previewVersion = mapped.GetProperty("previewVersion").GetInt64() });
        Assert.Equal(HttpStatusCode.Conflict, apply.StatusCode);
        Assert.Contains("rename-collision", await apply.Content.ReadAsStringAsync());
        Assert.Equal(before, app.CatalogFingerprint());
    }

    [Fact]
    public async Task Applied_rename_cannot_be_replayed()
    {
        await using var app = await TestApp.StartAsync();
        var v1 = TestData.Document("k", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(v1);
        var id = app.Db(db => db.CatalogObjects.Single().Id);
        var preview = await Preview(app, Renamed(v1));
        var mapped = await Rename(app, preview, id, "sales", "customer_v2");
        var path = $"/api/imports/{preview.GetProperty("previewId")}/apply";
        Assert.True((await app.Client.PostAsJsonAsync(path,
            new { previewVersion = mapped.GetProperty("previewVersion").GetInt64() })).IsSuccessStatusCode);
        var replay = await app.Client.PostAsJsonAsync(path,
            new { previewVersion = mapped.GetProperty("previewVersion").GetInt64() });
        Assert.Equal(HttpStatusCode.Conflict, replay.StatusCode);
        Assert.Contains("preview-already-applied", await replay.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("rename-source-not-found")]
    [InlineData("rename-source-absent")]
    [InlineData("rename-target-not-added")]
    [InlineData("rename-duplicate-source")]
    public async Task Planner_reports_collision_diagnostics(string code)
    {
        await using var app = await TestApp.StartAsync();
        var v1 = TestData.Document("k", ["sales"], [TestData.Customer("sales"), TestData.Orders("sales")]);
        await app.ImportAsync(v1);
        var ids = app.Db(db => db.CatalogObjects.OrderBy(o => o.Id).Select(o => o.Id).ToList());
        var preview = await Preview(app, TestData.Clone(v1));
        object[] items = code switch
        {
            "rename-source-not-found" => [new { fromObjectId = 999_999L, to = new { schema = "sales", name = "new" } }],
            "rename-source-absent" => [new { fromObjectId = ids[0], to = new { schema = "sales", name = "new" } }],
            "rename-target-not-added" => [new { fromObjectId = ids[0], to = new { schema = "sales", name = "missing" } }],
            _ =>
            [
                new { fromObjectId = ids[0], to = new { schema = "sales", name = "new1" } },
                new { fromObjectId = ids[0], to = new { schema = "sales", name = "new2" } },
            ],
        };
        var response = await app.Client.PutAsJsonAsync($"/api/imports/{preview.GetProperty("previewId")}/renames", new { items });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").EnumerateArray(),
            e => e.GetProperty("code").GetString() == code);
    }

    private static SnapshotDocument Renamed(SnapshotDocument original)
    {
        var next = TestData.Clone(original);
        next.Objects![0].Name += "_v2";
        return next;
    }

    private static async Task<JsonElement> Preview(TestApp app, SnapshotDocument doc)
    {
        var response = await app.PreviewFileAsync(doc);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.IsSuccessStatusCode, body.ToString());
        return body;
    }

    private static async Task<JsonElement> Rename(TestApp app, JsonElement preview, long id, string schema, string name)
    {
        var response = await app.Client.PutAsJsonAsync($"/api/imports/{preview.GetProperty("previewId")}/renames",
            new { items = new[] { new { fromObjectId = id, to = new { schema, name } } } });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.IsSuccessStatusCode, body.ToString());
        return body;
    }

    private static async Task<JsonElement> Apply(TestApp app, string previewId, long version)
    {
        var response = await app.Client.PostAsJsonAsync($"/api/imports/{previewId}/apply", new { previewVersion = version });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.IsSuccessStatusCode, body.ToString());
        return body;
    }
}
