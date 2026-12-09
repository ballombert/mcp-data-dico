using System.Net;
using System.Text;
using DataDico.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace DataDico.Tests.Security;

public class LocalRequestGuardTests
{
    [Fact]
    public async Task Remote_client_is_refused()
    {
        await using var app = await TestApp.StartAsync();
        var ctx = await app.App.GetTestServer().SendAsync(c =>
        {
            c.Request.Method = "GET";
            c.Request.Path = "/api/health";
            c.Request.Host = new("localhost");
            c.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.20");
        });
        Assert.Equal(403, ctx.Response.StatusCode);
    }

    [Fact]
    public async Task Loopback_client_is_accepted()
    {
        await using var app = await TestApp.StartAsync();
        var ctx = await app.App.GetTestServer().SendAsync(c =>
        {
            c.Request.Method = "GET";
            c.Request.Path = "/api/health";
            c.Request.Host = new("127.0.0.1", 5178);
            c.Connection.RemoteIpAddress = IPAddress.IPv6Loopback;
        });
        Assert.Equal(200, ctx.Response.StatusCode);
    }

    [Fact]
    public async Task Foreign_host_header_is_refused()
    {
        await using var app = await TestApp.StartAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Host = "evil.example";
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Mutation_without_request_header_is_refused()
    {
        await using var app = await TestApp.StartAsync();
        using var client = app.App.GetTestClient();
        var response = await client.PostAsync("/api/sources", TestApp.JsonBody(new { displayName = "X", engine = "mysql" }));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("missing-request-header", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, app.Db(db => db.Sources.Count()));
    }

    [Fact]
    public async Task Foreign_origin_is_refused()
    {
        await using var app = await TestApp.StartAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/sources") { Content = TestApp.JsonBody(new { displayName = "X", engine = "mysql" }) };
        request.Headers.Add("Origin", "https://evil.example");
        var response = await app.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("foreign-origin", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_api_route_returns_problem_404()
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.Client.GetAsync("/api/nope");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Mcp_post_without_origin_and_without_csrf_header_is_allowed()
    {
        await using var app = await TestApp.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        var response = await app.App.GetTestClient().SendAsync(request);

        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Mcp_post_with_foreign_origin_is_403()
    {
        await using var app = await TestApp.StartAsync();
        using var client = app.App.GetTestClient();
        using var request = McpPost();
        request.Headers.Add("Origin", "https://evil.example");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Mcp_post_with_null_origin_is_403()
    {
        await using var app = await TestApp.StartAsync();
        using var client = app.App.GetTestClient();
        using var request = McpPost();
        request.Headers.Add("Origin", "null");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Mcp_post_with_same_origin_is_allowed()
    {
        await using var app = await TestApp.StartAsync();
        using var client = app.App.GetTestClient();
        using var request = McpPost();
        request.Headers.Add("Origin", "http://127.0.0.1:80");

        var response = await client.SendAsync(request);
        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Mcp_with_foreign_host_is_400()
    {
        await using var app = await TestApp.StartAsync();
        using var request = McpPost();
        request.Headers.Host = "evil.example";

        Assert.Equal(HttpStatusCode.BadRequest,
            (await app.App.GetTestClient().SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Mcp_from_remote_ip_is_403()
    {
        await using var app = await TestApp.StartAsync();
        var context = await app.App.GetTestServer().SendAsync(c =>
        {
            c.Request.Method = "POST";
            c.Request.Path = "/mcp";
            c.Request.Host = new("localhost");
            c.Request.ContentType = "application/json";
            c.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.20");
        });

        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    [Fact]
    public async Task Mcp_post_text_plain_is_415()
    {
        await using var app = await TestApp.StartAsync();
        using var client = app.App.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent("{}", Encoding.UTF8, "text/plain"),
        };

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Api_post_still_requires_csrf_header()
    {
        await using var app = await TestApp.StartAsync();
        using var client = app.App.GetTestClient();
        var response = await client.PostAsync("/api/sources",
            TestApp.JsonBody(new { displayName = "X", engine = "mysql" }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static HttpRequestMessage McpPost() =>
        new(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
}
