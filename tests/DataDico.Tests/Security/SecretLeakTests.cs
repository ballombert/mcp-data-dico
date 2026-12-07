using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Shared.Introspection;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Security;

/// <summary>Le secret sentinelle ne doit apparaitre ni dans les reponses, ni dans les journaux, ni sur disque.</summary>
public class SecretLeakTests
{
    private const string Sentinel = "S3cret-Sentinel-42";

    [Fact]
    public async Task Secret_never_leaks_through_api_logs_or_files()
    {
        await using var app = await TestApp.StartAsync();
        var bodies = new List<string>();
        var created = await app.CreateSourceAsync();
        bodies.Add(created.ToString());
        var id = created.GetProperty("id").GetGuid();

        bodies.Add(await (await app.Client.PostAsync($"/api/sources/{id}/test", null)).Content.ReadAsStringAsync());
        bodies.Add(await (await app.Client.GetAsync($"/api/sources/{id}/schemas")).Content.ReadAsStringAsync());
        bodies.Add(await (await app.Client.GetAsync("/api/sources")).Content.ReadAsStringAsync());

        var start = await app.Client.PostAsync($"/api/sources/{id}/extractions", TestApp.JsonBody(new { schemas = new[] { "dd_sales" } }));
        var opId = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("operationId").GetString()!;
        bodies.Add((await app.WaitOperationAsync(opId)).ToString());
        bodies.Add(await (await app.Client.GetAsync($"/api/operations/{opId}/snapshot")).Content.ReadAsStringAsync());

        app.Introspector.Test = (s, _) => throw new SourceException(SourceErrorCategories.AuthenticationFailed, 1045,
            new InvalidOperationException($"Access denied (password {s.Password})"));
        bodies.Add(await (await app.Client.PostAsync($"/api/sources/{id}/test", null)).Content.ReadAsStringAsync());

        Assert.All(bodies, b => Assert.DoesNotContain(Sentinel, b));
        Assert.DoesNotContain(Sentinel, app.Logs.All);

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in Directory.EnumerateFiles(app.DataDir, "*", SearchOption.AllDirectories))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            Assert.DoesNotContain(Sentinel, await reader.ReadToEndAsync());
        }
    }
}
