using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DataDico.Tests.Import;

public class EnrichedImportTests
{
    [Fact]
    public async Task Existing_object_technical_part_is_not_overwritten()
    {
        await using var app = await TestApp.StartAsync();
        var initial = TestData.Snapshot("enriched", "s");
        await app.ImportAsync(initial);
        var id = app.Db(db => db.CatalogObjects.First().Id);
        var nativeType = app.Db(db => db.CatalogObjects.Include(o => o.Columns).First(o => o.Id == id).Columns.First().NativeType);
        var doc = Enriched(initial);
        doc.Objects![0].Columns![0].NativeType = "CHANGED";
        await app.ImportAsync(doc, target: app.Db(db => db.Sources.Single().Id), resolution: "associate");
        Assert.Equal(nativeType, app.Db(db => db.CatalogObjects.Include(o => o.Columns).First(o => o.Id == id).Columns.First().NativeType));
    }

    [Fact]
    public async Task Enriched_import_never_retires_or_reactivates()
    {
        await using var app = await TestApp.StartAsync();
        var initial = TestData.Snapshot("enriched", "s");
        initial.Objects![0].Columns!.Clear();
        initial.Objects![0].Columns!.Add(TestData.Col("id", 1));
        await app.ImportAsync(initial);
        var objectId = app.Db(db => db.CatalogObjects.First().Id);
        app.Db(db => { var o = db.CatalogObjects.First(x => x.Id == objectId); o.Status = CatalogStatus.Retired; db.SaveChanges(); return 0; });
        var doc = Enriched(initial);
        doc.Objects![0].Status = CatalogStatus.Active;
        await app.ImportAsync(doc, "associate", app.Db(db => db.Sources.Single().Id));
        Assert.Equal(CatalogStatus.Retired, app.Db(db => db.CatalogObjects.First(x => x.Id == objectId).Status));
        Assert.Equal(CatalogStatus.Active, app.Db(db => db.CatalogObjects.Single(o => o.Name == "orders").Status));
    }

    [Fact]
    public async Task Annotation_for_missing_column_is_reported_target_missing()
    {
        await using var app = await TestApp.StartAsync();
        var initial = TestData.Snapshot("key", "s");
        await app.ImportAsync(initial);
        var doc = Enriched(initial);
        var missing = TestData.Col("missing", 9);
        missing.Status = CatalogStatus.Active;
        missing.Annotation = new ColumnAnnotation
        {
            DescriptionStatus = "documented", Description = "Description", EnumValues = []
        };
        doc.Objects![0].Columns!.Add(missing);
        var preview = await app.PreviewFileAsync(doc, "associate", app.Db(db => db.Sources.Single().Id));
        var json = System.Text.Json.JsonDocument.Parse(await preview.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(1, json.GetProperty("annotations").GetProperty("targetMissing").GetInt32());
    }

    [Fact]
    public async Task Null_relation_pair_is_rejected_by_http_validation()
    {
        await using var app = await TestApp.StartAsync();
        var doc = Enriched(TestData.Snapshot("null-pair", "s"));
        doc.Relations =
        [
            new DictionaryRelation
            {
                Key = "relation", Description = "Description",
                From = new() { Schema = "s", Name = "orders" }, To = new() { Schema = "s", Name = "customer" },
                ColumnPairs = [null!],
            },
        ];
        var response = await app.PreviewFileAsync(doc);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid-document", (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("code").GetString());
    }

    [Fact]
    public async Task Null_enum_value_is_rejected_by_http_validation()
    {
        await using var app = await TestApp.StartAsync();
        var doc = Enriched(TestData.Snapshot("null-enum", "s"));
        doc.Objects![0].Columns![0].Annotation = new ColumnAnnotation
            { DescriptionStatus = "undocumented", EnumValues = [null!] };
        var response = await app.PreviewFileAsync(doc);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid-document", (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("code").GetString());
    }

    [Fact]
    public async Task Annotation_whitespace_and_boundaries_match_http_annotation_rules()
    {
        await using var app = await TestApp.StartAsync();
        var invalid = Enriched(TestData.Snapshot("bounds", "s"));
        invalid.Objects![0].Annotation = new ObjectAnnotation
            { DescriptionStatus = "documented", Description = "   ", Domain = new string('x', 101) };
        invalid.Objects[0].Columns![0].Annotation = new ColumnAnnotation
        {
            DescriptionStatus = "documented", Description = "ok", IsSensitive = false,
            EnumValues = [new() { Value = new string('v', 201), Label = "   " }],
        };
        var invalidResponse = await app.PreviewFileAsync(invalid);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        var valid = Enriched(TestData.Snapshot("bounds-valid", "s"));
        valid.Objects![0].Annotation = new ObjectAnnotation
        {
            DescriptionStatus = "documented", Description = $"  {new string('d', 4000)}  ",
            Domain = $" {new string('x', 100)} ",
        };
        valid.Objects[0].Columns![0].Annotation = new ColumnAnnotation
        {
            DescriptionStatus = "documented", Description = "  utile  ", IsSensitive = true,
            EnumValues = [new() { Value = new string('v', 200), Label = $" {new string('l', 500)} " }],
        };
        await app.ImportAsync(valid);
        app.Db(db =>
        {
            var o = db.CatalogObjects.Include(x => x.Columns).Single(x => x.Name == "customer");
            Assert.Equal(new string('d', 4000), o.Description);
            Assert.Equal(new string('x', 100), o.Domain);
            var c = o.Columns.Single(x => x.Name == "id");
            Assert.Equal("utile", c.Description);
            Assert.Equal(new string('l', 500), c.EnumValues.Single().Label);
            return 0;
        });
    }

    private static SnapshotDocument Enriched(SnapshotDocument technical)
    {
        var doc = TestData.Clone(technical);
        doc.FormatVersion = "1.1";
        doc.Kind = SnapshotDocument.EnrichedDictionaryKind;
        doc.ExportedAt = DateTimeOffset.UtcNow;
        doc.ExtractedAt = null;
        doc.Relations = [];
        foreach (var o in doc.Objects!)
        {
            o.Status = "active";
            foreach (var c in o.Columns!) c.Status = "active";
        }
        return doc;
    }
}
