using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Tests.Infrastructure;
using DataDico.Shared.Catalog;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Tests.Relations;

public class BusinessRelationsTests
{
    private static async Task<Seed> SeedAsync(TestApp app, string key = "relations-key")
    {
        await app.ImportAsync(TestData.Snapshot(key, "sales"));
        return app.Db(db =>
        {
            var orders = db.CatalogObjects.Include(o => o.Columns).Single(o => o.Name == "orders");
            var customer = db.CatalogObjects.Include(o => o.Columns).Single(o => o.Name == "customer");
            return new Seed(orders.Id, customer.Id,
                orders.Columns.OrderBy(c => c.Ordinal).Skip(1).Select(c => c.Id).ToArray(),
                customer.Columns.OrderBy(c => c.Ordinal).Select(c => c.Id).ToArray());
        });
    }

    private static object Body(Seed s, string description = "Jointure metier") => new
    {
        fromObjectId = s.OrdersId, toObjectId = s.CustomerId, name = "commande-client", description,
        columnPairs = new[]
        {
            new { fromColumnId = s.OrderColumns[0], toColumnId = s.CustomerColumns[0] },
            new { fromColumnId = s.OrderColumns[1], toColumnId = s.CustomerColumns[1] },
        },
    };

    private static async Task<HttpResponseMessage> PutAsync(TestApp app, string id, long version, object body) =>
        await app.Client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/relations/{id}")
        {
            Content = JsonContent.Create(body),
            Headers = { IfMatch = { new System.Net.Http.Headers.EntityTagHeaderValue($"\"{version}\"") } },
        });

    [Fact]
    public async Task Create_composite_relation_keeps_pair_order()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var seed = await SeedAsync(app);
            var response = await app.Client.PostAsJsonAsync("/api/relations", Body(seed));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.NotNull(response.Headers.Location);
            Assert.Equal("\"1\"", response.Headers.ETag?.ToString());
            var relation = await response.Content.ReadFromJsonAsync<JsonElement>();
            var pairs = relation.GetProperty("columnPairs").EnumerateArray().ToArray();
            Assert.Equal(new[] { 1, 2 }, pairs.Select(x => x.GetProperty("ordinal").GetInt32()));
            Assert.Equal(seed.OrderColumns, pairs.Select(x => x.GetProperty("from").GetProperty("columnId").GetInt64()));
        }
    }

    [Fact]
    public async Task Object_detail_lists_business_relations_apart_from_foreign_keys()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var seed = await SeedAsync(app);
            await app.Client.PostAsJsonAsync("/api/relations", Body(seed));
            var detail = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/objects/{seed.OrdersId}");
            Assert.NotEmpty(detail.GetProperty("foreignKeys").EnumerateArray());
            var relation = Assert.Single(detail.GetProperty("businessRelations").EnumerateArray());
            Assert.Equal("business", relation.GetProperty("type").GetString());
        }
    }

    [Fact]
    public async Task Relation_survives_restart()
    {
        var dir = Directory.CreateTempSubdirectory("datadico-relations-").FullName;
        try
        {
            string key;
            await using (var app = await TestApp.StartAsync(dir))
            {
                var seed = await SeedAsync(app);
                var created = await app.Client.PostAsJsonAsync("/api/relations", Body(seed));
                key = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("key").GetString()!;
            }
            await using (var app = await TestApp.StartAsync(dir))
            {
                var list = await app.Client.GetFromJsonAsync<JsonElement>("/api/relations?status=all");
                Assert.Equal(key, Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("key").GetString());
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Incomplete_pair_is_rejected_with_path()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var seed = await SeedAsync(app);
            var body = new
            {
                fromObjectId = seed.OrdersId, toObjectId = seed.CustomerId, description = "Une explication",
                columnPairs = new object[]
                {
                    new { fromColumnId = seed.OrderColumns[0], toColumnId = seed.CustomerColumns[0] },
                    new { fromColumnId = seed.OrderColumns[1] },
                },
            };
            var response = await app.Client.PostAsJsonAsync("/api/relations", body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e =>
                e.GetProperty("path").GetString() == "columnPairs[1].toColumnId"
                && e.GetProperty("code").GetString() == "pair-incomplete");
        }
    }

    [Fact]
    public async Task Column_of_other_object_is_rejected_with_path()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var seed = await SeedAsync(app);
            var response = await app.Client.PostAsJsonAsync("/api/relations", new
            {
                fromObjectId = seed.OrdersId, toObjectId = seed.CustomerId, description = "Une explication",
                columnPairs = new[] { new { fromColumnId = seed.CustomerColumns[0], toColumnId = seed.CustomerColumns[1] } },
            });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e =>
                e.GetProperty("path").GetString() == "columnPairs[0].fromColumnId"
                && e.GetProperty("code").GetString() == "column-not-in-object");
        }
    }

    [Fact]
    public async Task Rejected_relation_writes_nothing()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var seed = await SeedAsync(app);
            var before = app.Db(db => db.BusinessRelations.Count());
            await app.Client.PostAsJsonAsync("/api/relations", new
            {
                fromObjectId = seed.OrdersId, toObjectId = seed.CustomerId, description = "Une explication",
                columnPairs = Array.Empty<object>(),
            });
            Assert.Equal(before, app.Db(db => db.BusinessRelations.Count()));
        }
    }

    [Fact]
    public async Task Duplicate_relation_returns_409()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var seed = await SeedAsync(app);
            var first = await app.Client.PostAsJsonAsync("/api/relations", Body(seed));
            var existingId = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
            var duplicate = await app.Client.PostAsJsonAsync("/api/relations", Body(seed));
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
            var problem = await duplicate.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(existingId, problem.GetProperty("existingId").GetString());
        }
    }

    [Fact]
    public async Task Concurrent_duplicate_relations_allow_only_one_creation()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var seed = await SeedAsync(app);
            var responses = await Task.WhenAll(
                app.Client.PostAsJsonAsync("/api/relations", Body(seed)),
                app.Client.PostAsJsonAsync("/api/relations", Body(seed)));
            Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
            var duplicate = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
            Assert.Equal("relation-duplicate",
                (await duplicate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
            Assert.Equal(1, app.Db(db => db.BusinessRelations.Count()));
        }
    }

    [Fact]
    public async Task Stale_version_returns_409()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var seed = await SeedAsync(app);
            var created = await app.Client.PostAsJsonAsync("/api/relations", Body(seed));
            var relation = await created.Content.ReadFromJsonAsync<JsonElement>();
            var id = relation.GetProperty("id").GetString()!;
            Assert.Equal(HttpStatusCode.OK, (await PutAsync(app, id, 1, Body(seed, "Premiere mise a jour"))).StatusCode);
            var stale = await PutAsync(app, id, 1, Body(seed, "Version obsolete"));
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            Assert.Equal("annotation-conflict", (await stale.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Import_recomputes_relation_as_orphaned()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var seed = await SeedAsync(app);
            await app.Client.PostAsJsonAsync("/api/relations", Body(seed));
            var doc = TestData.Snapshot("relations-key", "sales");
            doc.Objects = doc.Objects!.Where(o => o.Name != "customer").ToList();
            doc.Objects.Single(o => o.Name == "orders").ForeignKeys = [];
            doc.Scope!.Complete = true;
            await app.ImportAsync(doc, resolution: null);
            var relation = Assert.Single((await app.Client.GetFromJsonAsync<JsonElement>("/api/relations?status=all"))
                .GetProperty("items").EnumerateArray());
            Assert.Equal("orphaned", relation.GetProperty("status").GetString());
            Assert.Contains("to-object-retired", relation.GetProperty("orphanReasons").EnumerateArray()
                .Select(x => x.GetString()));
        }
    }

    private sealed record Seed(long OrdersId, long CustomerId, long[] OrderColumns, long[] CustomerColumns);
}
