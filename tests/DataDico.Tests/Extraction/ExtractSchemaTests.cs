using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Shared.Contract;
using DataDico.Shared.Introspection;
using DataDico.Shared.Operations;
using DataDico.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DataDico.Tests.Extraction;

public class ExtractSchemaTests
{
    private static async Task<(Guid SourceId, string OperationId)> StartAsync(TestApp app, params string[] schemas)
    {
        var id = (await app.CreateSourceAsync()).GetProperty("id").GetGuid();
        var response = await app.Client.PostAsync($"/api/sources/{id}/extractions", TestApp.JsonBody(new { schemas }));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var opId = body.GetProperty("operationId").GetString()!;
        Assert.EndsWith(opId, response.Headers.Location!.ToString());
        return (id, opId);
    }

    [Fact]
    public async Task Extraction_runs_in_background_and_produces_valid_snapshot()
    {
        await using var app = await TestApp.StartAsync();
        var (sourceId, opId) = await StartAsync(app, "dd_sales");
        var op = await app.WaitOperationAsync(opId);
        Assert.Equal("succeeded", op.GetProperty("state").GetString());
        Assert.True(op.GetProperty("snapshotAvailable").GetBoolean());
        Assert.True(op.GetProperty("snapshotComplete").GetBoolean());

        var snapshot = await app.Client.GetAsync($"/api/operations/{opId}/snapshot");
        Assert.Equal(HttpStatusCode.OK, snapshot.StatusCode);
        Assert.Equal("attachment", snapshot.Content.Headers.ContentDisposition!.DispositionType);
        var bytes = await snapshot.Content.ReadAsByteArrayAsync();
        var doc = await SnapshotJson.ReadAsync(new MemoryStream(bytes), default);
        Assert.Empty(new SnapshotValidator(new SnapshotLimits()).Validate(doc));
        Assert.Equal(["dd_sales"], doc.Scope!.Schemas);
        Assert.All(doc.Objects!, obj => Assert.Equal("dd_sales", obj.Schema));
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain("db.local", text);
        Assert.DoesNotContain("reader", text);
        Assert.DoesNotContain("S3cret", text);
        ContractSchema.AssertValid(text);

        var source = await app.Client.GetFromJsonAsync<JsonElement>($"/api/sources/{sourceId}");
        Assert.Equal(doc.Source!.Key, source.GetProperty("key").GetString());
        Assert.Equal(0, app.Db(db => db.CatalogObjects.Count()));
    }

    [Theory]
    [InlineData(new string[0], "required")]
    [InlineData(new[] { "a", "a" }, "duplicate")]
    [InlineData(new[] { "" }, "invalid-value")]
    public async Task Invalid_scope_is_rejected(string[] schemas, string code)
    {
        await using var app = await TestApp.StartAsync();
        var id = (await app.CreateSourceAsync()).GetProperty("id").GetGuid();
        var response = await app.Client.PostAsync($"/api/sources/{id}/extractions", TestApp.JsonBody(new { schemas }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(code, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unconfigured_source_cannot_be_extracted()
    {
        await using var app = await TestApp.StartAsync();
        var id = (await app.CreateSourceAsync(configured: false)).GetProperty("id").GetGuid();
        var response = await app.Client.PostAsync($"/api/sources/{id}/extractions", TestApp.JsonBody(new { schemas = new[] { "x" } }));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("source-not-configured", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Incomplete_scope_is_flagged_on_operation()
    {
        await using var app = await TestApp.StartAsync();
        app.Introspector.Extract = (schemas, _, _) => Task.FromResult(new ExtractionResult("8.4.0",
            TestData.Snapshot("k", schemas.ToArray()).Objects!, false, ["completeness-not-proven:dd_sales"]));
        var (_, opId) = await StartAsync(app, "dd_sales");
        var op = await app.WaitOperationAsync(opId);
        Assert.Equal("succeeded", op.GetProperty("state").GetString());
        Assert.False(op.GetProperty("snapshotComplete").GetBoolean());
        Assert.Contains("completeness-not-proven:dd_sales", op.GetProperty("warnings").ToString());
    }

    [Fact]
    public async Task Source_failure_marks_operation_failed_with_category()
    {
        await using var app = await TestApp.StartAsync();
        app.Introspector.Extract = (_, _, _) => throw new SourceException(SourceErrorCategories.SchemaInaccessible);
        var (_, opId) = await StartAsync(app, "dd_sales");
        var op = await app.WaitOperationAsync(opId);
        Assert.Equal("failed", op.GetProperty("state").GetString());
        Assert.Equal("schema-inaccessible", op.GetProperty("error").GetProperty("code").GetString());
        var snapshot = await app.Client.GetAsync($"/api/operations/{opId}/snapshot");
        Assert.Equal(HttpStatusCode.NotFound, snapshot.StatusCode);
    }

    [Fact]
    public async Task Logs_carry_the_correlation_id_shown_to_the_user()
    {
        await using var app = await TestApp.StartAsync();
        app.Introspector.Extract = (_, _, _) => throw new SourceException(SourceErrorCategories.SchemaInaccessible);
        var (_, opId) = await StartAsync(app, "dd_sales");
        var op = await app.WaitOperationAsync(opId);
        var correlation = op.GetProperty("correlationId").GetString()!;
        // La ligne de fin est ecrite juste apres le passage a l'etat final.
        for (var i = 0; i < 100 && !app.Logs.All.Contains("terminee"); i++) await Task.Delay(20);
        var finished = app.Logs.Messages.Single(m => m.Contains("terminee"));
        Assert.Contains(correlation, finished);
        Assert.Contains(opId, finished);
        Assert.Contains("schema-inaccessible", finished);
    }

    [Fact]
    public async Task Cancel_stops_running_extraction()
    {
        await using var app = await TestApp.StartAsync();
        var started = new TaskCompletionSource();
        app.Introspector.Extract = async (_, _, ct) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException();
        };
        var (_, opId) = await StartAsync(app, "dd_sales");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var cancel = await app.Client.PostAsync($"/api/operations/{opId}/cancel", null);
        Assert.True(cancel.IsSuccessStatusCode);
        var op = await app.WaitOperationAsync(opId);
        Assert.Equal("cancelled", op.GetProperty("state").GetString());

        var again = await app.Client.PostAsync($"/api/operations/{opId}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Timeout_marks_operation_failed()
    {
        await using var app = await TestApp.StartAsync(configure: s =>
            s.AddSingleton(new OperationOptions { ExtractionTimeout = TimeSpan.FromMilliseconds(200) }));
        app.Introspector.Extract = async (_, _, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException();
        };
        var (_, opId) = await StartAsync(app, "dd_sales");
        var op = await app.WaitOperationAsync(opId);
        Assert.Equal("failed", op.GetProperty("state").GetString());
        Assert.Equal("timeout", op.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Operations_are_listed_and_unknown_returns_404()
    {
        await using var app = await TestApp.StartAsync();
        var (sourceId, opId) = await StartAsync(app, "dd_sales");
        await app.WaitOperationAsync(opId);
        var list = await app.Client.GetFromJsonAsync<JsonElement>($"/api/operations?sourceId={sourceId}");
        Assert.Contains(list.EnumerateArray(), o => o.GetProperty("id").GetString() == opId);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Client.GetAsync($"/api/operations/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Snapshot_can_be_previewed_from_operation_without_upload()
    {
        await using var app = await TestApp.StartAsync();
        var (sourceId, opId) = await StartAsync(app, "dd_sales");
        await app.WaitOperationAsync(opId);
        var preview = await app.Client.PostAsync("/api/imports/preview", TestApp.JsonBody(new { snapshotOperationId = opId }));
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ready", body.GetProperty("status").GetString());
        Assert.Equal(sourceId, body.GetProperty("target").GetProperty("sourceId").GetGuid());
        Assert.Equal(2, body.GetProperty("diff").GetProperty("added").GetInt32());
    }
}
