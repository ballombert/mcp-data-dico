using DataDico.Features.Catalog.Annotate;
using DataDico.Features.Catalog.BrowseCatalog;
using DataDico.Features.Catalog.Domains;
using DataDico.Features.Extraction.ExportSnapshot;
using DataDico.Features.Extraction.ExtractSchema;
using DataDico.Features.Export.ExportDictionary;
using DataDico.Features.Hosting.EmbeddedUi;
using DataDico.Features.Import;
using DataDico.Features.Import.ApplyImport;
using DataDico.Features.Import.PreviewImport;
using DataDico.Features.Import.ResolveSource;
using DataDico.Features.Import.ResolveConflicts;
using DataDico.Features.Mcp.HttpTransport;
using DataDico.Features.Operations.TrackOperation;
using DataDico.Features.Relations.BusinessRelations;
using DataDico.Features.Sync.SchemaDrift;
using DataDico.Features.Sync.RenameMapping;
using DataDico.Features.Sources.DeclareSource;
using DataDico.Features.Sources.ListSchemas;
using DataDico.Features.Sources.TestConnection;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Shared.Http;
using DataDico.Shared.Introspection;
using DataDico.Shared.Operations;
using DataDico.Shared.Secrets;
using DataDico.Shared.Security;
using DataDico.Shared.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DataDico.Features.Hosting.Startup;

public static class AppHost
{
    public static WebApplicationBuilder CreateBuilder(AppPaths paths, int port)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = Environments.Production,
        });
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(o => { o.SingleLine = true; o.IncludeScopes = true; });
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);

        var limits = new SnapshotLimits();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.ListenLocalhost(port);
            k.Limits.MaxRequestBodySize = limits.MaxImportBytes + 1024 * 1024;
            k.AddServerHeader = false;
        });

        var s = builder.Services;
        s.AddCatalog(paths.DataDir);
        s.AddSingleton(paths);
        s.AddSingleton(limits);
        s.AddSingleton<SnapshotValidator>();
        s.AddSingleton(new SnapshotStore(paths.SnapshotsDir));
        s.AddSingleton<ISecretResolver>(new SecretResolver(paths.DataDir));
        s.AddSingleton<IIntrospectorFactory, IntrospectorFactory>();
        s.AddSingleton<ConnectionSettingsFactory>();
        s.AddSingleton(TimeProvider.System);
        s.AddSingleton(new OperationOptions());
        s.AddSingleton<OperationRegistry>();
        s.AddSingleton<PreviewStore>();
        s.AddScoped<SourceResolver>();
        s.AddScoped<TestConnectionHandler>();
        s.AddScoped<ExtractSchemaHandler>();
        s.AddScoped<PreviewImportHandler>();
        s.AddScoped<ApplyImportHandler>();
        s.AddScoped<ResolveConflictsHandler>();
        s.AddScoped<SearchCatalogHandler>();
        s.AddScoped<GetObjectHandler>();
        s.AddScoped<AnnotateHandler>();
        s.AddScoped<RelationStatusService>();
        s.AddScoped<RelationValidator>();
        s.AddScoped<BusinessRelationsHandler>();
        s.AddScoped<ExportDictionaryHandler>();
        s.AddScoped<SchemaDriftHandler>();
        s.AddScoped<RenameMappingHandler>();
        s.AddScoped<DomainsHandler>();
        s.AddScoped<DomainExchange>();
        s.AddDataDicoMcpHttp();

        s.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);
        s.AddProblemDetails();
        s.AddExceptionHandler<ProblemExceptionHandler>();
        return builder;
    }

    public static WebApplication Build(WebApplicationBuilder builder)
    {
        var app = builder.Build();
        app.UseMiddleware<CorrelationMiddleware>();
        app.UseExceptionHandler();
        app.UseMiddleware<LocalRequestGuard>();
        app.UseEmbeddedUi();
        // Routage explicite apres les fichiers statiques : sinon le repli SPA est selectionne pour /assets/* et
        // StaticFileMiddleware ignore la requete (endpoint deja choisi).
        app.UseRouting();

        app.MapHealth();
        app.MapDeclareSource();
        app.MapTestConnection();
        app.MapListSchemas();
        app.MapExtractSchema();
        app.MapTrackOperation();
        app.MapExportSnapshot();
        app.MapPreviewImport();
        app.MapApplyImport();
        app.MapResolveConflicts();
        app.MapBrowseCatalog();
        app.MapAnnotate();
        app.MapBusinessRelations();
        app.MapExportDictionary();
        app.MapSchemaDrift();
        app.MapRenameMapping();
        app.MapDomains();
        app.MapApiNotFound();
        app.MapDataDicoMcp();
        app.MapEmbeddedUiFallback();
        return app;
    }

    /// <summary>Migrations sous verrou puis purge des instantanes expires ; a appeler avant le demarrage.</summary>
    public static async Task InitializeAsync(WebApplication app, CancellationToken ct = default)
    {
        await app.Services.GetRequiredService<CatalogDatabase>().MigrateAsync(app.Services, ct);
        var time = app.Services.GetRequiredService<TimeProvider>();
        app.Services.GetRequiredService<SnapshotStore>().PurgeOlderThan(time.GetUtcNow().UtcDateTime - SnapshotStore.Retention);
    }

    private static void MapApiNotFound(this IEndpointRouteBuilder app) =>
        app.Map("/api/{**rest}", (HttpContext ctx) =>
            Problems.Result(ctx, StatusCodes.Status404NotFound, "not-found", "Ressource inconnue."));
}
