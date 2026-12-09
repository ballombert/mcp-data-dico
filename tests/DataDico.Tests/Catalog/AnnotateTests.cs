using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Catalog;

public class AnnotateTests
{
    private static async Task<(TestApp App, long ObjectId, long ColumnId)> SeededAsync()
    {
        var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("annotation-key", "sales"));
        return (app, app.Db(db => db.CatalogObjects.First().Id),
            app.Db(db => db.CatalogColumns.First().Id));
    }

    private static async Task<HttpResponseMessage> PutAsync(TestApp app, string type, object id, long version, object body) =>
        await app.Client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/catalog/{type}/{id}/annotation")
        {
            Content = JsonContent.Create(body),
            Headers = { IfMatch = { new System.Net.Http.Headers.EntityTagHeaderValue($"\"{version}\"") } },
        });

    [Fact]
    public async Task Object_annotation_persists_separately_from_native_comment()
    {
        var (app, id, _) = await SeededAsync();
        await using (app)
        {
            var put = await PutAsync(app, "objects", id, 1, new
            {
                descriptionStatus = "documented", description = "Commandes clients validees",
                domain = "Ventes", isIgnored = false,
            });
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            Assert.Equal("\"2\"", put.Headers.ETag?.ToString());
            var detail = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/objects/{id}");
            Assert.Equal("Commandes clients validees", detail.GetProperty("annotation").GetProperty("description").GetString());
            Assert.Equal("Ventes", detail.GetProperty("annotation").GetProperty("domain").GetString());
            Assert.NotEqual(detail.GetProperty("nativeComment").GetString(), detail.GetProperty("annotation").GetProperty("description").GetString());
        }
    }

    [Fact]
    public async Task Technical_reimport_keeps_annotation_and_updates_native_comment()
    {
        var (app, id, _) = await SeededAsync();
        await using (app)
        {
            Assert.Equal(HttpStatusCode.OK, (await PutAsync(app, "objects", id, 1, new
            {
                descriptionStatus = "documented", description = "Description humaine",
                domain = (string?)null, isIgnored = false,
            })).StatusCode);
            var doc = TestData.Snapshot("annotation-key", "sales");
            doc.Objects![0].Comment = "Nouveau commentaire natif";
            await app.ImportAsync(doc, resolution: null);
            var detail = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/objects/{id}");
            Assert.Equal("Nouveau commentaire natif", detail.GetProperty("nativeComment").GetString());
            Assert.Equal("Description humaine", detail.GetProperty("annotation").GetProperty("description").GetString());
            Assert.Equal(2, detail.GetProperty("annotationVersion").GetInt64());
        }
    }

    [Fact]
    public async Task Clear_description_shows_in_undocumented_and_cleared_filters()
    {
        var (app, id, _) = await SeededAsync();
        await using (app)
        {
            await PutAsync(app, "objects", id, 1, new
            {
                descriptionStatus = "documented", description = "mot-secret-humain",
                domain = "Ventes", isIgnored = false,
            });
            await PutAsync(app, "objects", id, 2, new
            {
                descriptionStatus = "cleared", description = (string?)null,
                domain = "Ventes", isIgnored = false,
            });
            var undocumented = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?filter=undocumented");
            Assert.DoesNotContain(undocumented.GetProperty("items").EnumerateArray(), x => x.GetProperty("id").GetInt64() == id);
            var cleared = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?filter=cleared");
            Assert.Contains(cleared.GetProperty("items").EnumerateArray(), x => x.GetProperty("id").GetInt64() == id);
        }
    }

    [Fact]
    public async Task Search_matches_new_description_not_old()
    {
        var (app, id, _) = await SeededAsync();
        await using (app)
        {
            await PutAsync(app, "objects", id, 1, new
            {
                descriptionStatus = "documented", description = "ancien-terme",
                domain = "Ventes", isIgnored = false,
            });
            await PutAsync(app, "objects", id, 2, new
            {
                descriptionStatus = "documented", description = "nouveau-terme",
                domain = "Ventes", isIgnored = false,
            });
            var old = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=ancien-terme");
            var updated = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?q=nouveau-terme");
            Assert.Equal(0, old.GetProperty("total").GetInt32());
            Assert.Equal(1, updated.GetProperty("total").GetInt32());
        }
    }

    [Fact]
    public async Task Cannot_return_to_undocumented_after_clear()
    {
        var (app, id, _) = await SeededAsync();
        await using (app)
        {
            await PutAsync(app, "objects", id, 1, new
            {
                descriptionStatus = "cleared", description = (string?)null, domain = (string?)null, isIgnored = false,
            });
            var response = await PutAsync(app, "objects", id, 2, new
            {
                descriptionStatus = "undocumented", description = (string?)null, domain = (string?)null, isIgnored = false,
            });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("invalid-description-transition", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("sources")]
    [InlineData("columns")]
    public async Task Source_and_column_descriptions_can_be_edited_and_cleared(string type)
    {
        var (app, _, columnId) = await SeededAsync();
        await using (app)
        {
            object id = type == "sources" ? app.Db(db => db.Sources.Single().Id) : columnId;
            object extra = type == "sources"
                ? new { descriptionStatus = "documented", description = "utile" }
                : new { descriptionStatus = "documented", description = "utile", isSensitive = false,
                    enumValues = Array.Empty<object>() };
            Assert.Equal(HttpStatusCode.OK, (await PutAsync(app, type, id, 1, extra)).StatusCode);
            object cleared = type == "sources"
                ? new { descriptionStatus = "cleared", description = (string?)null }
                : new { descriptionStatus = "cleared", description = (string?)null, isSensitive = false,
                    enumValues = Array.Empty<object>() };
            Assert.Equal(HttpStatusCode.OK, (await PutAsync(app, type, id, 2, cleared)).StatusCode);
        }
    }

    [Fact]
    public async Task Column_enum_values_and_sensitive_flag_persist_in_order()
    {
        var dir = Directory.CreateTempSubdirectory("datadico-annotations-restart-").FullName;
        try
        {
            long objectId;
            long columnId;
            await using (var app = await TestApp.StartAsync(dir))
            {
                await app.ImportAsync(TestData.Snapshot("annotation-key", "sales"));
                objectId = app.Db(db => db.CatalogObjects.First().Id);
                columnId = app.Db(db => db.CatalogColumns.First().Id);
                var put = await PutAsync(app, "columns", columnId, 1, new
                {
                    descriptionStatus = "documented", description = "Etat",
                    isSensitive = true,
                    enumValues = new[] { new { value = "P", label = "Preparation" }, new { value = "E", label = "Expedie" } },
                });
                Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            }
            await using (var app = await TestApp.StartAsync(dir))
            {
                var detail = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/objects/{objectId}");
                var annotation = detail.GetProperty("columns").EnumerateArray()
                    .Single(c => c.GetProperty("id").GetInt64() == columnId).GetProperty("annotation");
                Assert.True(annotation.GetProperty("isSensitive").GetBoolean());
                Assert.Equal(new[] { "P", "E" }, annotation.GetProperty("enumValues").EnumerateArray()
                    .Select(x => x.GetProperty("value").GetString()).ToArray());
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task Column_annotation_never_calls_introspector()
    {
        var (app, _, columnId) = await SeededAsync();
        await using (app)
        {
            app.Introspector.FailIfCalled = true;
            var before = app.Introspector.Calls;
            var response = await PutAsync(app, "columns", columnId, 1, new
            {
                descriptionStatus = "undocumented", description = (string?)null, isSensitive = true,
                enumValues = Array.Empty<object>(),
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(before, app.Introspector.Calls);
        }
    }

    [Fact]
    public async Task Ignored_object_remains_searchable_readable_and_editable()
    {
        var (app, id, _) = await SeededAsync();
        await using (app)
        {
            await PutAsync(app, "objects", id, 1, new
            {
                descriptionStatus = "undocumented", description = (string?)null,
                domain = "Archive", isIgnored = true,
            });
            foreach (var filter in new[] { "all", "ignored" })
            {
                var result = await app.Client.GetFromJsonAsync<JsonElement>($"/api/catalog/search?filter={filter}");
                Assert.Contains(result.GetProperty("items").EnumerateArray(), x => x.GetProperty("id").GetInt64() == id);
            }
            Assert.Equal(HttpStatusCode.OK, (await app.Client.GetAsync($"/api/catalog/objects/{id}")).StatusCode);
            var edit = await PutAsync(app, "objects", id, 2, new
            {
                descriptionStatus = "documented", description = "Encore editable",
                domain = "Archive", isIgnored = true,
            });
            Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        }
    }

    [Fact]
    public async Task Undocumented_filter_excludes_annotations_without_description()
    {
        var (app, id, _) = await SeededAsync();
        await using (app)
        {
            var otherId = app.Db(db => db.CatalogObjects.Single(o => o.Id != id).Id);
            Assert.Equal(HttpStatusCode.OK, (await PutAsync(app, "objects", id, 1, new
            {
                descriptionStatus = "undocumented", description = (string?)null, domain = "Ventes", isIgnored = false,
            })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await PutAsync(app, "objects", otherId, 1, new
            {
                descriptionStatus = "undocumented", description = (string?)null, domain = (string?)null, isIgnored = true,
            })).StatusCode);

            var result = await app.Client.GetFromJsonAsync<JsonElement>("/api/catalog/search?filter=undocumented");
            Assert.DoesNotContain(result.GetProperty("items").EnumerateArray(), x =>
                x.GetProperty("id").GetInt64() == id || x.GetProperty("id").GetInt64() == otherId);
        }
    }

    [Fact]
    public async Task Missing_if_match_returns_428()
    {
        var (app, id, _) = await SeededAsync();
        await using (app)
        {
            var response = await app.Client.PutAsJsonAsync($"/api/catalog/objects/{id}/annotation", new
            {
                descriptionStatus = "undocumented", description = (string?)null, domain = (string?)null, isIgnored = false,
            });
            Assert.Equal(HttpStatusCode.PreconditionRequired, response.StatusCode);
        }
    }

    [Fact]
    public async Task Stale_if_match_returns_409_with_current()
    {
        var (app, id, _) = await SeededAsync();
        await using (app)
        {
            await PutAsync(app, "objects", id, 1, new
            {
                descriptionStatus = "documented", description = "premier", domain = (string?)null, isIgnored = false,
            });
            var stale = await PutAsync(app, "objects", id, 1, new
            {
                descriptionStatus = "documented", description = "second", domain = (string?)null, isIgnored = false,
            });
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            var problem = await stale.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, problem.GetProperty("currentVersion").GetInt64());
            Assert.Equal("premier", problem.GetProperty("current").GetProperty("description").GetString());
        }
    }
}
