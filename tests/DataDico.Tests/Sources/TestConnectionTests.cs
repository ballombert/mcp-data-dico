using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Shared.Introspection;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Sources;

public class TestConnectionTests
{
    [Fact]
    public async Task Success_reports_version_and_passes_resolved_secret()
    {
        await using var app = await TestApp.StartAsync();
        var id = (await app.CreateSourceAsync()).GetProperty("id").GetGuid();
        var response = await app.Client.PostAsync($"/api/sources/{id}/test", null);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("ok").GetBoolean(), body.ToString());
        Assert.Equal("8.4.0", body.GetProperty("serverVersion").GetString());
        Assert.Equal("S3cret-Sentinel-42", Assert.Single(app.Introspector.Settings).Password);
        Assert.DoesNotContain("S3cret", body.ToString());
    }

    [Fact]
    public async Task Missing_secret_is_reported_without_calling_source()
    {
        await using var app = await TestApp.StartAsync();
        app.Secrets.Values.Clear();
        app.Introspector.FailIfCalled = true;
        var id = (await app.CreateSourceAsync()).GetProperty("id").GetGuid();
        var body = await (await app.Client.PostAsync($"/api/sources/{id}/test", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("ok").GetBoolean());
        Assert.Equal("secret-missing", body.GetProperty("category").GetString());
        Assert.Equal(0, app.Introspector.Calls);
    }

    [Theory]
    [InlineData(SourceErrorCategories.AuthenticationFailed)]
    [InlineData(SourceErrorCategories.Unreachable)]
    [InlineData(SourceErrorCategories.Timeout)]
    public async Task Failures_are_categorised_without_leaking_details(string category)
    {
        await using var app = await TestApp.StartAsync();
        app.Introspector.Test = (_, _) => throw new SourceException(category, 1045, new InvalidOperationException("detail interne S3cret-Sentinel-42"));
        var id = (await app.CreateSourceAsync()).GetProperty("id").GetGuid();
        var response = await app.Client.PostAsync($"/api/sources/{id}/test", null);
        var text = await response.Content.ReadAsStringAsync();
        var body = JsonDocument.Parse(text).RootElement;
        Assert.False(body.GetProperty("ok").GetBoolean());
        Assert.Equal(category, body.GetProperty("category").GetString());
        Assert.DoesNotContain("S3cret", text);
        Assert.DoesNotContain("S3cret", app.Logs.All);
    }

    [Fact]
    public async Task Not_configured_source_is_not_tested()
    {
        await using var app = await TestApp.StartAsync();
        app.Introspector.FailIfCalled = true;
        var id = (await app.CreateSourceAsync(configured: false)).GetProperty("id").GetGuid();
        var body = await (await app.Client.PostAsync($"/api/sources/{id}/test", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("ok").GetBoolean());
        Assert.Equal("not-configured", body.GetProperty("category").GetString());
    }

    [Fact]
    public async Task List_schemas_reports_completeness()
    {
        await using var app = await TestApp.StartAsync();
        var id = (await app.CreateSourceAsync()).GetProperty("id").GetGuid();
        var response = await app.Client.GetAsync($"/api/sources/{id}/schemas");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var schemas = body.GetProperty("schemas").EnumerateArray().ToDictionary(s => s.GetProperty("name").GetString()!);
        Assert.True(schemas["dd_sales"].GetProperty("completenessProven").GetBoolean());
        Assert.False(schemas["dd_hr"].GetProperty("completenessProven").GetBoolean());
    }

    [Fact]
    public async Task List_schemas_on_unconfigured_source_returns_409()
    {
        await using var app = await TestApp.StartAsync();
        var id = (await app.CreateSourceAsync(configured: false)).GetProperty("id").GetGuid();
        var response = await app.Client.GetAsync($"/api/sources/{id}/schemas");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
