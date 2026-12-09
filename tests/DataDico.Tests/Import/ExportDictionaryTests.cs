using System.Text.Json;
using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Import;

public class ExportDictionaryTests
{
    [Fact]
    public async Task Export_then_import_into_empty_catalog_preserves_everything()
    {
        await using var source = await TestApp.StartAsync();
        var sourceId = Seed(source);
        source.Introspector.FailIfCalled = true;
        var before = source.CatalogFingerprint();

        var exported = await source.Client.GetAsync($"/api/sources/{sourceId}/dictionary");
        exported.EnsureSuccessStatusCode();
        var json = await exported.Content.ReadAsStringAsync();
        var doc = JsonSerializer.Deserialize<SnapshotDocument>(json, SnapshotJson.Options)!;

        Assert.Equal(before, source.CatalogFingerprint());
        Assert.Equal("1.1", doc.FormatVersion);
        Assert.Equal(3, doc.Objects!.Count);
        Assert.Single(doc.Relations!);
        Assert.Equal(CatalogStatus.Retired, doc.Objects.Single(o => o.Name == "legacy").Status);

        await using var destination = await TestApp.StartAsync();
        await destination.ImportAsync(doc);
        var reexport = await destination.Client.GetAsync(
            $"/api/sources/{destination.Db(db => db.Sources.Single().Id)}/dictionary");
        reexport.EnsureSuccessStatusCode();
        var imported = JsonSerializer.Deserialize<SnapshotDocument>(
            await reexport.Content.ReadAsStringAsync(), SnapshotJson.Options)!;

        AssertEquivalent(doc, imported);
        Assert.Equal(0, source.Introspector.Calls);
    }

    [Fact]
    public async Task Relations_are_rebuilt_with_different_internal_ids()
    {
        await using var source = await TestApp.StartAsync();
        Seed(source);
        var document = JsonSerializer.Deserialize<SnapshotDocument>(
            await (await source.Client.GetAsync($"/api/sources/{source.Db(db => db.Sources.Single().Id)}/dictionary"))
                .Content.ReadAsStringAsync(), SnapshotJson.Options)!;

        await using var destination = await TestApp.StartAsync();
        await destination.CreateSourceAsync("Decalage");
        await destination.ImportAsync(TestData.Snapshot("other", "other"));
        await destination.ImportAsync(document);
        var importedSourceId = destination.Db(db => db.Sources.Single(s => s.Key == "portable-key").Id);
        var relation = destination.Db(db => db.BusinessRelations.Single(r => r.SourceId == importedSourceId));
        var ids = destination.Db(db => (
            from: db.CatalogObjects.Single(o => o.SourceId == importedSourceId && o.Name == "orders").Id,
            to: db.CatalogObjects.Single(o => o.SourceId == importedSourceId && o.Name == "customer").Id));
        Assert.Equal(ids.from, relation.FromObjectId);
        Assert.Equal(ids.to, relation.ToObjectId);
    }

    [Fact]
    public async Task Reexport_after_import_is_equivalent()
    {
        await using var source = await TestApp.StartAsync();
        Seed(source);
        var original = JsonSerializer.Deserialize<SnapshotDocument>(
            await (await source.Client.GetAsync($"/api/sources/{source.Db(db => db.Sources.Single().Id)}/dictionary"))
                .Content.ReadAsStringAsync(), SnapshotJson.Options)!;
        await using var destination = await TestApp.StartAsync();
        await destination.ImportAsync(original);
        var reexport = JsonSerializer.Deserialize<SnapshotDocument>(
            await (await destination.Client.GetAsync(
                $"/api/sources/{destination.Db(db => db.Sources.Single().Id)}/dictionary"))
                .Content.ReadAsStringAsync(), SnapshotJson.Options)!;
        AssertEquivalent(original, reexport);
    }

    [Fact]
    public async Task Export_contains_no_internal_ids_connection_fields_or_secret()
    {
        await using var app = await TestApp.StartAsync();
        Seed(app);
        var response = await app.Client.GetAsync($"/api/sources/{app.Db(db => db.Sources.Single().Id)}/dictionary");
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("S3cret-Sentinel-42", text, StringComparison.Ordinal);
        Assert.DoesNotContain(app.Secrets.Values["crm"], text, StringComparison.Ordinal);
        Assert.DoesNotContain("S3cret-Sentinel-42", app.Logs.All, StringComparison.Ordinal);
        foreach (var forbidden in new[] { "\"objectId\"", "\"columnId\"", "\"sourceId\"", "\"annotationVersion\"",
                     "\"annotatedAt\"", "\"secretRef\"", "\"username\"", "\"host\"", "\"port\"", "\"encrypt\"",
                     "\"trustServerCertificate\"" })
            Assert.DoesNotContain(forbidden, text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Export_does_not_change_catalog()
    {
        await using var app = await TestApp.StartAsync();
        Seed(app);
        var before = app.CatalogFingerprint();
        (await app.Client.GetAsync($"/api/sources/{app.Db(db => db.Sources.Single().Id)}/dictionary")).EnsureSuccessStatusCode();
        Assert.Equal(before, app.CatalogFingerprint());
    }

    [Fact]
    public async Task Export_never_calls_introspector()
    {
        await using var app = await TestApp.StartAsync();
        Seed(app);
        app.Introspector.FailIfCalled = true;
        (await app.Client.GetAsync($"/api/sources/{app.Db(db => db.Sources.Single().Id)}/dictionary")).EnsureSuccessStatusCode();
        Assert.Equal(0, app.Introspector.Calls);
    }

    private static Guid Seed(TestApp app) => app.Db(db =>
    {
        var source = new Source
        {
            Key = "portable-key", DisplayName = "CRM enrichi", Engine = "mysql", Host = "db.local",
            Database = "crm", Username = "reader", SecretRef = "crm", Description = "Catalogue commercial",
            DescriptionStatus = DescriptionStatus.Documented, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
        var customer = Object("customer", DescriptionStatus.Documented, "Clients");
        customer.Domain = "Ventes";
        var id = Column("id", 1);
        var code = Column("code", 2);
        code.DescriptionStatus = DescriptionStatus.Documented;
        code.Description = "Code client";
        code.IsSensitive = true;
        code.EnumValues = [new EnumValue("A", "Actif"), new EnumValue("I", "Inactif")];
        customer.Columns.Add(id);
        customer.Columns.Add(code);
        var orders = Object("orders", DescriptionStatus.Undocumented, null);
        orders.Columns.Add(Column("id", 1));
        orders.Columns.Add(Column("customer_code", 2));
        var legacy = Object("legacy", DescriptionStatus.Cleared, null);
        legacy.Status = CatalogStatus.Retired;
        legacy.RetiredAt = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        legacy.Columns.Add(Column("id", 1));
        legacy.Columns[0].Status = CatalogStatus.Retired;
        legacy.Columns[0].RetiredAt = legacy.RetiredAt;
        source.Aliases = [];
        db.Sources.Add(source);
        customer.Source = orders.Source = legacy.Source = source;
        db.CatalogObjects.AddRange(customer, orders, legacy);
        db.SaveChanges();
        db.BusinessRelations.Add(new BusinessRelationEntity
        {
            Key = "relation-key", SourceId = source.Id, FromObjectId = orders.Id, ToObjectId = customer.Id,
            Name = "commande-client", Description = "Lien portable", CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            ColumnPairs = [new BusinessRelationColumnEntity
            {
                Ordinal = 1, FromColumnId = orders.Columns[1].Id, ToColumnId = code.Id
            }]
        });
        db.SaveChanges();
        return source.Id;
    });

    private static CatalogObject Object(string name, string status, string? description) => new()
    {
        Schema = "sales", Name = name, Kind = "table", DescriptionStatus = status, Description = description,
        PrimaryKeyJson = null, UniqueConstraintsJson = "[]", ForeignKeysJson = "[]", IndexesJson = "[]",
        CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };

    private static CatalogColumn Column(string name, int ordinal) => new()
    {
        Name = name, Ordinal = ordinal, DataType = "string", NativeType = "varchar(32)"
    };

    private static void AssertEquivalent(SnapshotDocument expected, SnapshotDocument actual)
    {
        expected.ExportedAt = actual.ExportedAt;
        expected.Generator = actual.Generator;
        expected.Source!.ServerVersion = actual.Source!.ServerVersion;
        var a = JsonSerializer.Serialize(expected, SnapshotJson.Options);
        var b = JsonSerializer.Serialize(actual, SnapshotJson.Options);
        Assert.Equal(a, b);
    }
}
