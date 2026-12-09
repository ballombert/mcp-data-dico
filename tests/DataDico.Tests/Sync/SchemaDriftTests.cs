using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Introspection;
using DataDico.Shared.Operations;
using DataDico.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DataDico.Tests.Sync;

public class SchemaDriftTests
{
    [Fact]
    public async Task Preview_lists_added_column_type_change_and_native_comment_change()
    {
        await using var app = await TestApp.StartAsync();
        var before = TestData.Document("key", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(before);
        var after = TestData.Clone(before);
        var amount = after.Objects![0].Columns![1];
        amount.NativeType = "varchar(50)";
        amount.Comment = "Adresse complete";
        after.Objects[0].Columns!.Add(TestData.Col("status", 4, "varchar(1)"));
        before.Objects![0].Kind = "view";
        await app.ImportAsync(before);
        after.Objects![0].Kind = "table";
        after.Objects[0].Comment = "Nouveau commentaire objet";

        var preview = await (await app.PreviewFileAsync(after)).Content.ReadFromJsonAsync<JsonElement>();
        var item = preview.GetProperty("diff").GetProperty("items").EnumerateArray().Single();
        var changes = item.GetProperty("changes").EnumerateArray().ToList();
        Assert.Contains(changes, c => c.GetProperty("code").GetString() == "column-added"
            && c.GetProperty("column").GetString() == "status"
            && c.GetProperty("before").ValueKind == JsonValueKind.Null
            && c.GetProperty("after").GetString() == "varchar(1)");
        Assert.Contains(changes, c => c.GetProperty("code").GetString() == "column-type-changed"
            && c.GetProperty("before").GetString() == "varchar"
            && c.GetProperty("after").GetString() == "varchar(50)");
        Assert.Contains(changes, c => c.GetProperty("code").GetString() == "column-comment-changed"
            && c.GetProperty("before").GetString() == "Adresse de contact"
            && c.GetProperty("after").GetString() == "Adresse complete");
        Assert.Contains(changes, c => c.GetProperty("code").GetString() == "kind-changed"
            && c.GetProperty("before").GetString() == "view"
            && c.GetProperty("after").GetString() == "table");
        Assert.Contains(changes, c => c.GetProperty("code").GetString() == "comment-changed"
            && c.GetProperty("before").GetString() == "Clients"
            && c.GetProperty("after").GetString() == "Nouveau commentaire objet");
    }

    [Fact]
    public async Task Preview_writes_nothing()
    {
        await using var app = await TestApp.StartAsync(configure: services =>
            services.AddSingleton<IIntrospectorFactory>(new ThrowingIntrospector()));
        await app.ImportAsync(TestData.Document("key", ["sales"], [TestData.Customer("sales")]));
        var fingerprint = app.CatalogFingerprint();
        var changed = TestData.Document("key", ["sales"], [TestData.Customer("sales")]);
        changed.Objects![0].Comment = "Nouveau";

        var response = await app.PreviewFileAsync(changed);
        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(fingerprint, app.CatalogFingerprint());
    }

    [Fact]
    public async Task Apply_keeps_annotations_and_shows_new_technical_metadata()
    {
        await using var app = await TestApp.StartAsync();
        var first = TestData.Document("key", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(first);
        app.Db(db =>
        {
            var o = db.CatalogObjects.Include(x => x.Columns).Single();
            o.DescriptionStatus = DescriptionStatus.Documented;
            o.Description = "Clients actifs";
            o.AnnotationVersion = 7;
            var c = o.Columns.Single(x => x.Name == "email");
            c.DescriptionStatus = DescriptionStatus.Documented;
            c.Description = "Courriel metier";
            c.AnnotationVersion = 11;
            db.SaveChanges();
            return 0;
        });
        var second = TestData.Clone(first);
        second.Objects![0].Columns![1].NativeType = "varchar(255)";
        second.Objects[0].Columns[1].Comment = "Contact technique";
        await app.ImportAsync(second);

        app.Db(db =>
        {
            var o = db.CatalogObjects.Include(x => x.Columns).Single();
            Assert.Equal("Clients actifs", o.Description);
            Assert.Equal(7, o.AnnotationVersion);
            var c = o.Columns.Single(x => x.Name == "email");
            Assert.Equal("varchar(255)", c.NativeType);
            Assert.Equal("Contact technique", c.NativeComment);
            Assert.Equal("Courriel metier", c.Description);
            Assert.Equal(11, c.AnnotationVersion);
            return 0;
        });
    }

    [Fact]
    public async Task Annotated_flag_marks_impacted_items()
    {
        await using var app = await TestApp.StartAsync();
        var first = TestData.Document("key", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(first);
        app.Db(db =>
        {
            var o = db.CatalogObjects.Include(x => x.Columns).Single();
            o.Columns.Single(x => x.Name == "email").DescriptionStatus = DescriptionStatus.Documented;
            o.Columns.Single(x => x.Name == "email").Description = "Sens metier";
            db.SaveChanges();
            return 0;
        });
        var changed = TestData.Clone(first);
        changed.Objects![0].Columns![1].Comment = "Nouveau commentaire";
        var preview = await (await app.PreviewFileAsync(changed)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(preview.GetProperty("diff").GetProperty("items")[0].GetProperty("annotated").GetBoolean());
    }

    [Fact]
    public async Task Changes_endpoint_pages_beyond_500_items()
    {
        await using var app = await TestApp.StartAsync();
        var objects = Enumerable.Range(0, 501).Select(i =>
            TestData.Table("sales", $"t{i:D3}", TestData.Col("id", 1))).ToList();
        var first = TestData.Document("key", ["sales"], objects);
        await app.ImportAsync(first);
        foreach (var o in objects) o.Comment = "modifie";
        var preview = await (await app.PreviewFileAsync(TestData.Clone(first))).Content.ReadFromJsonAsync<JsonElement>();
        var id = preview.GetProperty("previewId").GetGuid();
        var response = await app.Client.GetAsync($"/api/imports/{id}/changes?change=modified&page=2&pageSize=500");
        var page = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.IsSuccessStatusCode, page.ToString());

        Assert.Equal(501, page.GetProperty("total").GetInt32());
        Assert.Single(page.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Diff_endpoint_filters_and_sorts_all_stored_items_before_pagination()
    {
        await using var app = await TestApp.StartAsync();
        var objects = Enumerable.Range(0, 501).Select(i =>
            TestData.Table("sales", $"t{i:D3}", TestData.Col("id", 1))).ToList();
        var first = TestData.Document("key", ["sales"], objects);
        await app.ImportAsync(first);
        foreach (var item in objects) item.Comment = "changed";
        var preview = await (await app.PreviewFileAsync(TestData.Clone(first))).Content.ReadFromJsonAsync<JsonElement>();
        var id = preview.GetProperty("previewId").GetGuid();

        var page = await app.Client.GetFromJsonAsync<JsonElement>(
            $"/api/imports/{id}/changes?search=T&sort=object&direction=desc&page=1&pageSize=1");
        Assert.Equal(501, page.GetProperty("total").GetInt32());
        Assert.Equal("t500", page.GetProperty("items")[0].GetProperty("name").GetString());
        var literalWildcard = await app.Client.GetFromJsonAsync<JsonElement>(
            $"/api/imports/{id}/changes?search=%25");
        Assert.Equal(0, literalWildcard.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Structured_drift_rows_filter_and_sort_globally_before_pagination()
    {
        await using var app = await TestApp.StartAsync();
        var objects = Enumerable.Range(0, 501).Select(i =>
            TestData.Table("sales", $"t{i:D3}", TestData.Col("id", 1))).ToList();
        var first = TestData.Document("key", ["sales"], objects);
        await app.ImportAsync(first);
        foreach (var item in objects) item.Comment = $"changed-{item.Name}";
        var preview = await (await app.PreviewFileAsync(TestData.Clone(first))).Content.ReadFromJsonAsync<JsonElement>();
        var id = preview.GetProperty("previewId").GetGuid();

        var page = await app.Client.GetFromJsonAsync<JsonElement>(
            $"/api/imports/{id}/changes/rows?change=comment-changed&sort=object&direction=desc&page=1&pageSize=1");
        Assert.Equal(501, page.GetProperty("total").GetInt32());
        Assert.Equal("t500", page.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal("comment-changed", page.GetProperty("items")[0].GetProperty("change").GetString());
        var invalidSort = await app.Client.GetAsync($"/api/imports/{id}/changes/rows?direction=asc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidSort.StatusCode);
        var overflow = await app.Client.GetAsync($"/api/imports/{id}/changes/rows?page=2147483647&pageSize=500");
        Assert.Equal(HttpStatusCode.BadRequest, overflow.StatusCode);
    }

    [Fact]
    public async Task Null_column_values_remain_after_named_columns_in_both_sort_directions()
    {
        await using var app = await TestApp.StartAsync();
        var first = TestData.Document("key", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(first);
        var changed = TestData.Clone(first);
        changed.Objects![0].Comment = "Changed object";
        changed.Objects[0].Columns![1].NativeType = "varchar(255)";
        var preview = await (await app.PreviewFileAsync(changed)).Content.ReadFromJsonAsync<JsonElement>();
        var id = preview.GetProperty("previewId").GetGuid();

        foreach (var direction in new[] { "asc", "desc" })
        {
            var page = await app.Client.GetFromJsonAsync<JsonElement>(
                $"/api/imports/{id}/changes/rows?sort=column&direction={direction}&pageSize=25");
            var rows = page.GetProperty("items").EnumerateArray().ToList();
            Assert.Equal("email", rows[0].GetProperty("column").GetString());
            Assert.Equal(JsonValueKind.Null, rows[^1].GetProperty("column").ValueKind);
        }
    }

    [Fact]
    public async Task Long_default_value_is_truncated_with_flag()
    {
        await using var app = await TestApp.StartAsync();
        var first = TestData.Document("key", ["sales"], [TestData.Customer("sales")]);
        await app.ImportAsync(first);
        var second = TestData.Clone(first);
        second.Objects![0].Columns![0].DefaultValue = new string('x', 600);
        var preview = await (await app.PreviewFileAsync(second)).Content.ReadFromJsonAsync<JsonElement>();
        var change = preview.GetProperty("diff").GetProperty("items")[0].GetProperty("changes").EnumerateArray()
            .Single(x => x.GetProperty("code").GetString() == "column-default-changed");

        Assert.Equal(500, change.GetProperty("after").GetString()!.Length);
        Assert.True(change.GetProperty("truncated").GetBoolean());
    }

    private sealed class ThrowingIntrospector : IIntrospectorFactory
    {
        public ISchemaIntrospector For(string engine) => throw new InvalidOperationException("Connexion source interdite.");
    }
}
