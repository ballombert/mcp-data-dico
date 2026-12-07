using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DataDico.Features.Hosting.Startup;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Shared.Introspection;
using DataDico.Shared.Secrets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DataDico.Tests.Infrastructure;

public sealed class TestApp : IAsyncDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly bool _ownsDir;

    private TestApp(string dataDir, bool ownsDir, WebApplication app, FakeIntrospector introspector, FakeSecrets secrets, LogSink logs)
    {
        DataDir = dataDir;
        _ownsDir = ownsDir;
        App = app;
        Introspector = introspector;
        Secrets = secrets;
        Logs = logs;
        Client = app.GetTestClient();
        Client.DefaultRequestHeaders.Add("X-DataDico-Request", "1");
    }

    public string DataDir { get; }
    public WebApplication App { get; }
    public HttpClient Client { get; }
    public FakeIntrospector Introspector { get; }
    public FakeSecrets Secrets { get; }
    public LogSink Logs { get; }
    public IServiceProvider Services => App.Services;

    public static async Task<TestApp> StartAsync(string? dataDir = null, Action<IServiceCollection>? configure = null,
        FakeSecrets? secrets = null)
    {
        var ownsDir = dataDir is null;
        dataDir ??= Directory.CreateTempSubdirectory("datadico-test-").FullName;
        var paths = DataDirectory.Ensure(dataDir);
        var builder = AppHost.CreateBuilder(paths, 0);
        builder.WebHost.UseTestServer();
        var logs = new LogSink();
        builder.Logging.AddProvider(logs);
        builder.Logging.SetMinimumLevel(LogLevel.Debug);
        var introspector = new FakeIntrospector();
        secrets ??= new FakeSecrets();
        builder.Services.AddSingleton<IIntrospectorFactory>(introspector);
        builder.Services.AddSingleton<ISecretResolver>(secrets);
        configure?.Invoke(builder.Services);
        var app = AppHost.Build(builder);
        await AppHost.InitializeAsync(app);
        await app.StartAsync();
        return new TestApp(dataDir, ownsDir, app, introspector, secrets, logs);
    }

    public async ValueTask DisposeAsync()
    {
        await App.StopAsync();
        await App.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (_ownsDir)
            try { Directory.Delete(DataDir, true); } catch (IOException) { }
    }

    public T Db<T>(Func<CatalogDbContext, T> query)
    {
        using var scope = Services.CreateScope();
        return query(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
    }

    public async Task<JsonElement> CreateSourceAsync(string name = "CRM", string engine = "mysql", bool configured = true)
    {
        object body = configured
            ? new { displayName = name, engine, host = "db.local", database = "crm", username = "reader", secretRef = "crm" }
            : new { displayName = name, engine, database = "crm" };
        var response = await Client.PostAsJsonAsync("/api/sources", body);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static StringContent JsonBody(object value) => new(JsonSerializer.Serialize(value, Json), Encoding.UTF8, "application/json");

    public Task<HttpResponseMessage> PreviewFileAsync(SnapshotDocument doc, string? resolution = null, Guid? target = null) =>
        PreviewBytesAsync(JsonSerializer.SerializeToUtf8Bytes(doc, SnapshotJson.Options), resolution, target);

    public Task<HttpResponseMessage> PreviewBytesAsync(byte[] bytes, string? resolution = null, Guid? target = null)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        form.Add(file, "file", "snapshot.json");
        if (resolution is not null) form.Add(new StringContent(resolution), "resolution");
        if (target is not null) form.Add(new StringContent(target.ToString()!), "targetSourceId");
        return Client.PostAsync("/api/imports/preview", form);
    }

    /// <summary>Apercu puis application d'un document ; renvoie la reponse d'application.</summary>
    public async Task<JsonElement> ImportAsync(SnapshotDocument doc, string? resolution = "create", Guid? target = null)
    {
        var preview = await PreviewFileAsync(doc, resolution, target);
        var body = await preview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(preview.IsSuccessStatusCode, body.ToString());
        var id = body.GetProperty("previewId").GetString();
        var apply = await Client.PostAsync($"/api/imports/{id}/apply", null);
        var result = await apply.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(apply.IsSuccessStatusCode, result.ToString());
        return result;
    }

    public async Task<JsonElement> WaitOperationAsync(string operationId, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (true)
        {
            var op = await Client.GetFromJsonAsync<JsonElement>($"/api/operations/{operationId}");
            var state = op.GetProperty("state").GetString();
            if (state is "succeeded" or "failed" or "cancelled") return op;
            if (DateTime.UtcNow > deadline) throw new TimeoutException($"Operation toujours {state}");
            await Task.Delay(20);
        }
    }

    /// <summary>Empreinte du contenu SQLite pour verifier l'absence d'ecriture.</summary>
    public string CatalogFingerprint() => Db(db =>
        string.Join("|",
            db.Sources.OrderBy(s => s.Key).Select(s => s.Key + s.Revision + s.UpdatedAt.ToString()).ToList()
            .Concat(db.CatalogObjects.OrderBy(o => o.Id).Select(o => o.Id + o.Status + o.UpdatedAt.ToString() + o.IndexesJson).ToList())
            .Concat(db.CatalogColumns.OrderBy(c => c.Id).Select(c => c.Id + c.Status + c.NativeType).ToList())
            .Concat(db.SourceAliases.Select(a => a.ExternalKey).ToList())));
}

public sealed class FakeSecrets : ISecretResolver
{
    public ConcurrentDictionary<string, string> Values { get; } = new() { ["crm"] = "S3cret-Sentinel-42" };

    public SecretLookup Resolve(string secretRef) =>
        Values.TryGetValue(secretRef, out var v) ? new(SecretLookupStatus.Found, v) : new(SecretLookupStatus.Missing, null);
}

public sealed class LogSink : ILoggerProvider
{
    public ConcurrentQueue<string> Messages { get; } = new();
    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);
    public void Dispose() { }
    public string All => string.Join("\n", Messages);

    private sealed class Logger(LogSink sink, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            sink.Messages.Enqueue($"{category}: {formatter(state, exception)} {exception}");
    }
}
