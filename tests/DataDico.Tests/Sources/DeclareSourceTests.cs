using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Features.Sources.DeclareSource;
using DataDico.Shared.Catalog;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Sources;

public class DeclareSourceTests
{
    [Fact]
    public async Task Create_returns_stable_identity_without_secret()
    {
        await using var app = await TestApp.StartAsync();
        var created = await app.CreateSourceAsync();
        var id = created.GetProperty("id").GetGuid();
        var key = created.GetProperty("key").GetString();
        Assert.Equal(32, key!.Length);
        Assert.Equal("configured", created.GetProperty("connectionStatus").GetString());
        Assert.True(created.GetProperty("secretAvailable").GetBoolean());
        Assert.DoesNotContain("S3cret", created.ToString());

        var put = await app.Client.PutAsync($"/api/sources/{id}", TestApp.JsonBody(new
        {
            displayName = "CRM renomme", engine = "mysql", host = "db2.local", database = "crm", username = "reader", secretRef = "crm",
        }));
        var updated = await put.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(id, updated.GetProperty("id").GetGuid());
        Assert.Equal(key, updated.GetProperty("key").GetString());
        Assert.Equal("CRM renomme", updated.GetProperty("displayName").GetString());
    }

    [Theory]
    [InlineData("password")]
    [InlineData("pwd")]
    [InlineData("connectionString")]
    public async Task Secret_fields_are_rejected(string field)
    {
        await using var app = await TestApp.StartAsync();
        var body = $$"""{"displayName":"X","engine":"mysql","{{field}}":"S3cret-Sentinel-42"}""";
        var response = await app.Client.PostAsync("/api/sources", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.Contains("secret-in-request", text);
        Assert.DoesNotContain("S3cret", text);
        Assert.Equal(0, app.Db(db => db.Sources.Count()));
    }

    [Fact]
    public async Task Invalid_fields_return_validation_errors()
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.Client.PostAsync("/api/sources", TestApp.JsonBody(new { displayName = "", engine = "oracle" }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation-failed", problem.GetProperty("code").GetString());
        var paths = problem.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("path").GetString()).ToList();
        Assert.Contains("displayName", paths);
        Assert.Contains("engine", paths);
    }

    [Fact]
    public async Task Source_without_connection_is_not_configured()
    {
        await using var app = await TestApp.StartAsync();
        var created = await app.CreateSourceAsync(configured: false);
        Assert.Equal("not-configured", created.GetProperty("connectionStatus").GetString());
    }

    [Fact]
    public async Task Engine_change_is_refused_once_objects_exist()
    {
        await using var app = await TestApp.StartAsync();
        var created = await app.CreateSourceAsync();
        var id = created.GetProperty("id").GetGuid();
        await app.ImportAsync(TestData.Snapshot(created.GetProperty("key").GetString()!, "dd_sales"), resolution: null);

        var put = await app.Client.PutAsync($"/api/sources/{id}", TestApp.JsonBody(new { displayName = "CRM", engine = "sqlserver", database = "crm" }));
        Assert.Equal(HttpStatusCode.Conflict, put.StatusCode);
        Assert.Contains("engine-change-forbidden", await put.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Update_preserves_identity_and_existing_catalog_objects()
    {
        await using var app = await TestApp.StartAsync();
        var created = await app.CreateSourceAsync();
        var id = created.GetProperty("id").GetGuid();
        var key = created.GetProperty("key").GetString()!;
        await app.ImportAsync(TestData.Snapshot(key, "dd_sales"), resolution: null);
        var objectIds = app.Db(db => db.CatalogObjects.Where(o => o.SourceId == id).OrderBy(o => o.Id).Select(o => o.Id).ToArray());

        var response = await app.Client.PutAsync($"/api/sources/{id}", TestApp.JsonBody(new
        {
            displayName = "CRM renomme", engine = "mysql", host = "db.local", database = "crm", username = "reader", secretRef = "nouveau",
        }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, updated.GetProperty("id").GetGuid());
        Assert.Equal(key, updated.GetProperty("key").GetString());
        Assert.Equal("nouveau", updated.GetProperty("secretRef").GetString());
        Assert.Equal(2, objectIds.Length);
        Assert.Equal(objectIds, app.Db(db => db.CatalogObjects.Where(o => o.SourceId == id).OrderBy(o => o.Id).Select(o => o.Id).ToArray()));
        Assert.Equal(1, app.Db(db => db.Sources.Count(s => s.Key == key)));
    }

    [Fact]
    public async Task Put_ignores_description_since_R2()
    {
        await using var app = await TestApp.StartAsync();
        var created = await app.CreateSourceAsync();
        var id = created.GetProperty("id").GetGuid();
        var annotated = await app.Client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/catalog/sources/{id}/annotation")
        {
            Content = JsonContent.Create(new { descriptionStatus = "documented", description = "Annotation R2" }),
            Headers = { IfMatch = { new System.Net.Http.Headers.EntityTagHeaderValue("\"1\"") } },
        });
        Assert.Equal(HttpStatusCode.OK, annotated.StatusCode);
        var update = await app.Client.PutAsync($"/api/sources/{id}", TestApp.JsonBody(new
        {
            displayName = "CRM", engine = "mysql", database = "crm", description = new string('x', 4001),
        }));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var body = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Annotation R2", body.GetProperty("description").GetString());
        Assert.Equal("documented", body.GetProperty("descriptionStatus").GetString());
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(65535, false)]
    [InlineData(65536, true)]
    public void Validator_checks_port_boundaries(int port, bool invalid)
    {
        var request = new SourceRequest { DisplayName = "CRM", Engine = "mysql", Port = port };
        Assert.Equal(invalid, SourceRequestValidator.Validate(request).Any(i => i.Path == "port"));
    }

    [Theory]
    [InlineData(100, 255, 128, 128, false)]
    [InlineData(101, 255, 128, 128, true)]
    [InlineData(100, 256, 128, 128, true)]
    [InlineData(100, 255, 129, 128, true)]
    [InlineData(100, 255, 128, 129, true)]
    public void Validator_checks_string_boundaries(int name, int host, int database, int username, bool invalid)
    {
        var request = new SourceRequest
        {
            DisplayName = new string('a', name), Engine = "mysql", Host = new string('a', host),
            Database = new string('a', database), Username = new string('a', username),
        };
        Assert.Equal(invalid, SourceRequestValidator.Validate(request).Count > 0);
    }

    [Theory]
    [InlineData("crm.local_1-prod", false)]
    [InlineData("invalid ref", true)]
    public void Validator_checks_secret_reference(string secretRef, bool invalid)
    {
        var request = new SourceRequest { DisplayName = "CRM", Engine = "mysql", SecretRef = secretRef };
        Assert.Equal(invalid, SourceRequestValidator.Validate(request).Any(i => i.Path == "secretRef"));
    }

    [Theory]
    [InlineData(64, false)]
    [InlineData(65, true)]
    public void Validator_checks_secret_reference_length(int length, bool invalid)
    {
        var request = new SourceRequest { DisplayName = "CRM", Engine = "mysql", SecretRef = new string('a', length) };
        Assert.Equal(invalid, SourceRequestValidator.Validate(request).Any(i => i.Path == "secretRef"));
    }

    [Theory]
    [InlineData(4000, false)]
    [InlineData(4001, true)]
    public void Validator_checks_description_length(int length, bool invalid)
    {
        var request = new SourceRequest { DisplayName = "CRM", Engine = "mysql", Description = new string('a', length) };
        Assert.Equal(invalid, SourceRequestValidator.Validate(request).Any(i => i.Path == "description"));
    }

    [Fact]
    public void Validator_requires_database_for_sql_server()
    {
        var request = new SourceRequest { DisplayName = "CRM", Engine = "sqlserver" };
        Assert.Contains(SourceRequestValidator.Validate(request), i => i.Path == "database" && i.Code == "required");
        request.Database = "crm";
        Assert.Empty(SourceRequestValidator.Validate(request));
    }

    [Fact]
    public async Task Unknown_source_returns_404()
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.Client.GetAsync($"/api/sources/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Sources_survive_restart()
    {
        var dir = Directory.CreateTempSubdirectory("datadico-restart-").FullName;
        try
        {
            Guid id;
            await using (var app = await TestApp.StartAsync(dir))
                id = (await app.CreateSourceAsync()).GetProperty("id").GetGuid();
            await using (var app = await TestApp.StartAsync(dir))
            {
                var list = await app.Client.GetFromJsonAsync<JsonElement>("/api/sources");
                Assert.Contains(list.EnumerateArray(), s => s.GetProperty("id").GetGuid() == id);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(dir, true);
        }
    }
}
