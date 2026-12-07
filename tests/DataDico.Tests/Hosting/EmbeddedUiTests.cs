using System.Net;
using System.Net.Http.Headers;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Hosting;

// Necessite l'interface construite (npm run build) avant la compilation, comme dans tests/Dockerfile.
public class EmbeddedUiTests
{
    private static HttpRequestMessage Html(string path)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, path);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        return req;
    }

    [Fact]
    public async Task Serves_index_from_embedded_resources()
    {
        await using var app = await TestApp.StartAsync();
        var res = await app.Client.SendAsync(Html("/"));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("<div id=\"app\">", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Serves_assets_referenced_by_index()
    {
        await using var app = await TestApp.StartAsync();
        var index = await (await app.Client.SendAsync(Html("/"))).Content.ReadAsStringAsync();
        var assets = System.Text.RegularExpressions.Regex.Matches(index, "/assets/[^\"]+").Select(m => m.Value).ToList();
        Assert.NotEmpty(assets);
        foreach (var asset in assets)
        {
            var res = await app.Client.GetAsync(asset);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.NotEqual("text/html", res.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task Spa_fallback_serves_index_for_client_routes()
    {
        await using var app = await TestApp.StartAsync();
        var res = await app.Client.SendAsync(Html("/catalog/objects/12"));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/html", res.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<div id=\"app\">", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Api_404_is_not_rewritten_to_index()
    {
        await using var app = await TestApp.StartAsync();
        var res = await app.Client.SendAsync(Html("/api/catalog/objects/999999"));
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.DoesNotContain("<div id=\"app\">", await res.Content.ReadAsStringAsync());
    }
}
