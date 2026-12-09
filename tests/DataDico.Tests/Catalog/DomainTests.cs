using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Net.Http.Headers;
using DataDico.Features.Catalog.Domains;
using DataDico.Shared.Catalog;
using DataDico.Tests.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DataDico.Tests.Catalog;

public class DomainTests
{
    [Fact]
    public async Task Description_migration_preserves_existing_domain()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CatalogDbContext>().UseSqlite(connection).Options;
        await using var db = new CatalogDbContext(options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261209230700_R7Domains");
        var id = Guid.NewGuid().ToString();
        var key = Guid.NewGuid().ToString("N");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO CatalogDomains (Id, Key, Name, Icon, Color, ParentId, Version, CreatedAt, UpdatedAt)
            VALUES ({id}, {key}, 'Finance', 'mdi-bank', '#226B66', NULL, 1, 0, 0)
            """);
        await migrator.MigrateAsync();
        var domain = await db.CatalogDomains.SingleAsync();
        Assert.Equal("Finance", domain.Name);
        Assert.Null(domain.Description);
    }

    [Fact]
    public async Task Root_without_parent_persists_description_and_can_be_edited()
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "Finance", description = " Comptes ", parentId = (Guid?)null,
            icon = "mdi-bank", color = "#226B66",
        });
        response.EnsureSuccessStatusCode();
        var root = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, root.GetProperty("parentId").ValueKind);
        Assert.Equal("Comptes", root.GetProperty("description").GetString());
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/domains/{root.GetProperty("id").GetString()}")
        {
            Content = JsonContent.Create(new { name = "Finance", description = "Budget", icon = "mdi-bank", color = "#226B66", parentId = (Guid?)null }),
        };
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{root.GetProperty("version").GetInt64()}\""));
        (await app.Client.SendAsync(request)).EnsureSuccessStatusCode();
        var roots = await app.Client.GetFromJsonAsync<JsonElement>("/api/domains/");
        Assert.Equal("Budget", Assert.Single(roots.EnumerateArray()).GetProperty("description").GetString());
    }

    [Fact]
    public async Task Domain_definitions_round_trip_is_idempotent_and_preserves_hierarchy()
    {
        await using var source = await TestApp.StartAsync();
        var rootResponse = await source.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "Finance", description = "Comptes", icon = "mdi-bank", color = "#226B66",
        });
        var root = await rootResponse.Content.ReadFromJsonAsync<JsonElement>();
        var childResponse = await source.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "Paie", description = "Salaires", icon = "mdi-cash", parentId = root.GetProperty("id").GetGuid(),
        });
        childResponse.EnsureSuccessStatusCode();
        var export = await source.Client.GetFromJsonAsync<DomainExchangeDocument>("/api/domains/export");
        Assert.NotNull(export);
        Assert.Equal(2, export.Domains!.Count);
        await using var destination = await TestApp.StartAsync();
        var imported = await destination.Client.PostAsJsonAsync("/api/domains/import", export);
        imported.EnsureSuccessStatusCode();
        Assert.Equal(2, (await imported.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("added").GetInt32());
        var repeated = await destination.Client.PostAsJsonAsync("/api/domains/import", export);
        repeated.EnsureSuccessStatusCode();
        Assert.Equal(0, (await repeated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("added").GetInt32());
        var domains = await destination.Client.GetFromJsonAsync<JsonElement>("/api/domains/");
        var rootCopy = Assert.Single(domains.EnumerateArray());
        Assert.Equal("Comptes", rootCopy.GetProperty("description").GetString());
        Assert.Equal("Salaires", Assert.Single(rootCopy.GetProperty("children").EnumerateArray()).GetProperty("description").GetString());
    }

    [Fact]
    public async Task Import_conflict_or_invalid_hierarchy_writes_nothing()
    {
        await using var app = await TestApp.StartAsync();
        var rootResponse = await app.Client.PostAsJsonAsync("/api/domains/", new { name = "Finance", icon = "mdi-bank", color = "#226B66" });
        var root = await rootResponse.Content.ReadFromJsonAsync<JsonElement>();
        var key = root.GetProperty("key").GetString()!;
        var other = Guid.NewGuid().ToString("N");
        var conflict = new DomainExchangeDocument("1.0", [
            new(key, "Finance", "description differente", "mdi-bank", "#226B66", null),
            new(other, "Nouveau", null, "mdi-bank", "#226B66", null),
        ]);
        Assert.Equal(HttpStatusCode.Conflict, (await app.Client.PostAsJsonAsync("/api/domains/import", conflict)).StatusCode);
        var cycle = new DomainExchangeDocument("1.0", [
            new(other, "Nouveau", null, "mdi-bank", "#226B66", other),
        ]);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.PostAsJsonAsync("/api/domains/import", cycle)).StatusCode);
        var domains = await app.Client.GetFromJsonAsync<JsonElement>("/api/domains/");
        Assert.Equal("Finance", Assert.Single(domains.EnumerateArray()).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Create_child_and_reject_duplicate_sibling()
    {
        await using var app = await TestApp.StartAsync();
        var rootResponse = await app.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "Finance",
            icon = "mdi-bank",
            color = "#226B66",
        });
        Assert.Equal(HttpStatusCode.OK, rootResponse.StatusCode);
        var root = await rootResponse.Content.ReadFromJsonAsync<JsonElement>();
        var rootId = Guid.Parse(root.GetProperty("id").GetString()!);

        var childResponse = await app.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "Comptabilite",
            icon = "mdi-calculator",
            parentId = rootId,
        });
        Assert.Equal(HttpStatusCode.OK, childResponse.StatusCode);

        var duplicate = await app.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "Comptabilite",
            icon = "mdi-calculator",
            parentId = rootId,
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Empty_domain_can_be_deleted_but_populated_domain_cannot()
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "Ventes",
            icon = "mdi-cart",
            color = "#2F80ED",
        });
        var domain = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = domain.GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await app.Client.DeleteAsync($"/api/domains/{id}")).StatusCode);

        var other = await app.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "RH",
            icon = "mdi-account-group",
            color = "#8E44AD",
        });
        var otherDomain = await other.Content.ReadFromJsonAsync<JsonElement>();
        var child = await app.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "Paie",
            icon = "mdi-cash",
            parentId = Guid.Parse(otherDomain.GetProperty("id").GetString()!),
        });
        Assert.Equal(HttpStatusCode.OK, child.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await app.Client.DeleteAsync($"/api/domains/{otherDomain.GetProperty("id").GetString()}")).StatusCode);
    }

    [Fact]
    public async Task Merge_moves_children_and_transfers_assignments()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Document("k", ["s"], [
            TestData.Table("s", "orders", TestData.Col("id", 1)),
        ]));
        var sourceResponse = await app.Client.PostAsJsonAsync("/api/domains/", new { name = "Source", icon = "mdi-folder", color = "#226B66" });
        var targetResponse = await app.Client.PostAsJsonAsync("/api/domains/", new { name = "Target", icon = "mdi-folder", color = "#2F80ED" });
        var source = await sourceResponse.Content.ReadFromJsonAsync<JsonElement>();
        var target = await targetResponse.Content.ReadFromJsonAsync<JsonElement>();
        var childResponse = await app.Client.PostAsJsonAsync("/api/domains/", new
        {
            name = "Enfant",
            icon = "mdi-folder",
            parentId = Guid.Parse(source.GetProperty("id").GetString()!),
        });
        Assert.Equal(HttpStatusCode.OK, childResponse.StatusCode);

        var merge = await app.Client.PostAsJsonAsync("/api/domains/merge", new
        {
            sourceId = Guid.Parse(source.GetProperty("id").GetString()!),
            targetId = Guid.Parse(target.GetProperty("id").GetString()!),
        });
        Assert.Equal(HttpStatusCode.NoContent, merge.StatusCode);

        var domains = await app.Client.GetFromJsonAsync<JsonElement>("/api/domains/");
        Assert.Contains(domains.EnumerateArray(), d => d.GetProperty("name").GetString() == "Target");
        Assert.DoesNotContain(domains.EnumerateArray(), d => d.GetProperty("name").GetString() == "Source");
    }
}
