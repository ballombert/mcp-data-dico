using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace DataDico.Tests.Import;

public class ApplyImportAtomicityTests
{
    private sealed class FailingSaveInterceptor : SaveChangesInterceptor
    {
        public bool Armed;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            Armed ? throw new InvalidOperationException("panne simulee") : ValueTask.FromResult(result);
    }

    private sealed class CancelAfterCommitInterceptor : DbTransactionInterceptor
    {
        public CancellationTokenSource? Cts;
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            Cts?.Cancel();
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Failure_before_commit_rolls_back()
    {
        var interceptor = new FailingSaveInterceptor();
        await using var app = await TestApp.StartAsync(configure: s => s.AddSingleton<IInterceptor>(interceptor));
        await app.ImportAsync(TestData.Snapshot("k", "dd_sales"));
        var before = app.CatalogFingerprint();

        var v2 = TestData.Snapshot("k", "dd_sales", "dd_hr");
        var preview = await (await app.PreviewFileAsync(v2)).Content.ReadFromJsonAsync<JsonElement>();
        interceptor.Armed = true;
        var apply = await app.Client.PostAsync($"/api/imports/{preview.GetProperty("previewId").GetString()}/apply", null);
        interceptor.Armed = false;

        Assert.Equal(HttpStatusCode.InternalServerError, apply.StatusCode);
        Assert.Contains("correlationId", await apply.Content.ReadAsStringAsync());
        Assert.Equal(before, app.CatalogFingerprint());
    }

    [Fact]
    public async Task Client_abort_after_commit_keeps_import_applied()
    {
        var interceptor = new CancelAfterCommitInterceptor();
        await using var app = await TestApp.StartAsync(configure: s => s.AddSingleton<IInterceptor>(interceptor));
        var preview = await (await app.PreviewFileAsync(TestData.Snapshot("k", "dd_sales"), "create")).Content.ReadFromJsonAsync<JsonElement>();

        using var cts = new CancellationTokenSource();
        interceptor.Cts = cts;
        try
        {
            await app.Client.PostAsync($"/api/imports/{preview.GetProperty("previewId").GetString()}/apply", null, cts.Token);
        }
        catch (OperationCanceledException)
        {
        }

        Assert.Equal(1, app.Db(db => db.Sources.Single().Revision));
        Assert.Equal(2, app.Db(db => db.CatalogObjects.Count()));
    }
}
