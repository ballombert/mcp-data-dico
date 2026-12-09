using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Introspection;
using DataDico.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace DataDico.Tests.Sync;

public class RetiredObjectsTests
{
    [Fact]
    public async Task Complete_snapshot_of_one_schema_never_retires_other_schema()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("scoped", "dd_sales", "dd_crm"));
        var next = TestData.Snapshot("scoped", "dd_sales");
        next.Objects!.RemoveAll(o => o.Name == "orders");

        var preview = await (await app.PreviewFileAsync(next)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, preview.GetProperty("diff").GetProperty("retired").GetInt32());
        Assert.Equal(0, preview.GetProperty("retirement").GetProperty("absentNotRetired").GetInt32());
        await app.Client.PostAsync($"/api/imports/{preview.GetProperty("previewId").GetString()}/apply", null);

        app.Db(db =>
        {
            Assert.Equal(CatalogStatus.Retired, db.CatalogObjects.Single(o => o.Schema == "dd_sales" && o.Name == "orders").Status);
            Assert.All(db.CatalogObjects.Where(o => o.Schema == "dd_crm"), o => Assert.Equal(CatalogStatus.Active, o.Status));
            return 0;
        });
    }

    [Fact]
    public async Task Incomplete_snapshot_retires_nothing_and_reports_absent_count()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("partial", "dd_sales"));
        var next = TestData.Snapshot("partial", "dd_sales");
        next.Scope!.Complete = false;
        next.Scope.Warnings = ["completeness-not-proven:dd_sales"];
        next.Objects = [];

        var previewResponse = await app.PreviewFileAsync(next);
        var preview = await previewResponse.Content.ReadFromJsonAsync<JsonElement>();
        var retirement = preview.GetProperty("retirement");
        Assert.False(retirement.GetProperty("applied").GetBoolean());
        Assert.Equal("incomplete-snapshot", retirement.GetProperty("reason").GetString());
        Assert.Equal(2, retirement.GetProperty("absentNotRetired").GetInt32());
        Assert.Contains("completeness-not-proven:dd_sales", retirement.GetProperty("warnings").ToString());
        Assert.Contains("incomplete-snapshot-no-retirement", preview.GetProperty("warnings").ToString());
        await app.Client.PostAsync($"/api/imports/{preview.GetProperty("previewId").GetString()}/apply", null);

        Assert.All(app.Db(db => db.CatalogObjects.ToList()), o => Assert.Equal(CatalogStatus.Active, o.Status));
    }

    [Fact]
    public async Task Failed_extraction_snapshot_cannot_be_previewed()
    {
        await using var app = await TestApp.StartAsync();
        var source = await app.CreateSourceAsync();
        var key = source.GetProperty("key").GetString()!;
        var sourceId = source.GetProperty("id").GetGuid();
        await app.ImportAsync(TestData.Snapshot(key, "dd_sales"), resolution: null);
        var before = app.CatalogFingerprint();
        app.Introspector.Extract = (_, _, _) => throw new SourceException(SourceErrorCategories.SchemaInaccessible);

        var started = await app.Client.PostAsync($"/api/sources/{sourceId}/extractions",
            TestApp.JsonBody(new { schemas = new[] { "dd_sales" } }));
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var operation = await started.Content.ReadFromJsonAsync<JsonElement>();
        var operationId = operation.GetProperty("operationId").GetString()!;
        await app.WaitOperationAsync(operationId);
        var preview = await app.Client.PostAsync("/api/imports/preview",
            TestApp.JsonBody(new { snapshotOperationId = operationId }));
        var problem = await preview.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, preview.StatusCode);
        Assert.Equal("snapshot-not-available", problem.GetProperty("code").GetString());
        Assert.Equal(before, app.CatalogFingerprint());
    }

    [Fact]
    public async Task Absent_object_is_retired_with_annotations_kept()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("retirement", "sales"));
        var versions = app.Db(db =>
        {
            var obj = db.CatalogObjects.Include(o => o.Columns).Single(o => o.Name == "orders");
            obj.DescriptionStatus = DescriptionStatus.Documented;
            obj.Description = "Commandes";
            obj.AnnotationVersion = 7;
            var column = obj.Columns.Single(c => c.Name == "customer_id");
            column.DescriptionStatus = DescriptionStatus.Documented;
            column.Description = "Client";
            column.AnnotationVersion = 9;
            db.SaveChanges();
            return new { Object = obj.Id, ObjectVersion = obj.AnnotationVersion, ColumnVersion = column.AnnotationVersion };
        });
        var next = TestData.Snapshot("retirement", "sales");
        next.Objects!.RemoveAll(o => o.Name == "orders");
        await app.ImportAsync(next);
        app.Db(db =>
        {
            var obj = db.CatalogObjects.Include(o => o.Columns).Single(o => o.Id == versions.Object);
            Assert.Equal(CatalogStatus.Retired, obj.Status);
            Assert.Equal("Commandes", obj.Description);
            Assert.Equal(versions.ObjectVersion, obj.AnnotationVersion);
            var column = obj.Columns.Single(c => c.Name == "customer_id");
            Assert.Equal(CatalogStatus.Active, column.Status);
            Assert.Equal("Client", column.Description);
            Assert.Equal(versions.ColumnVersion, column.AnnotationVersion);
            return 0;
        });
    }

    [Fact]
    public async Task Relations_of_retired_object_become_orphaned_and_are_previewed()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("retirement-rel", "sales"));
        var relation = SeedRelation(app);
        var next = TestData.Snapshot("retirement-rel", "sales");
        next.Objects!.RemoveAll(o => o.Name == "orders");
        var preview = await (await app.PreviewFileAsync(next)).Content.ReadFromJsonAsync<JsonElement>();
        var impact = Assert.Single(preview.GetProperty("relations").GetProperty("impacted").EnumerateArray());
        Assert.Equal("valid", impact.GetProperty("before").GetString());
        Assert.Equal("orphaned", impact.GetProperty("after").GetString());
        Assert.Contains("from-object-retired", impact.GetProperty("reasons").ToString());
        await app.Client.PostAsync($"/api/imports/{preview.GetProperty("previewId").GetString()}/apply", null);
        var stored = app.Db(db => db.BusinessRelations.Single(r => r.Id == relation));
        Assert.Equal(RelationStatus.Orphaned, stored.Status);
        Assert.Contains("from-object-retired", stored.OrphanReasons);
    }

    [Fact]
    public async Task Retired_column_orphans_relation()
    {
        await using var app = await TestApp.StartAsync();
        await app.ImportAsync(TestData.Snapshot("retirement-col", "sales"));
        var relation = SeedRelation(app);
        var next = TestData.Snapshot("retirement-col", "sales");
        var orders = next.Objects!.Single(o => o.Name == "orders");
        orders.Columns!.RemoveAll(c => c.Name == "customer_id");
        orders.ForeignKeys = [];
        var result = await app.ImportAsync(next);
        Assert.Equal(1, result.GetProperty("counts").GetProperty("relationsOrphaned").GetInt32());
        var stored = app.Db(db => db.BusinessRelations.Single(r => r.Id == relation));
        Assert.Equal(RelationStatus.Orphaned, stored.Status);
        Assert.Contains(stored.OrphanReasons, x => x.StartsWith("column-retired:sales.orders.customer_id", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Reappeared_object_is_reactivated_with_annotations()
    {
        await using var app = await TestApp.StartAsync();
        var original = TestData.Snapshot("reactivate", "sales");
        await app.ImportAsync(original);
        var ids = app.Db(db =>
        {
            var obj = db.CatalogObjects.Single(o => o.Name == "orders");
            obj.Description = "Conservee";
            obj.DescriptionStatus = DescriptionStatus.Documented;
            obj.AnnotationVersion = 4;
            db.SaveChanges();
            return new { Id = obj.Id, Version = obj.AnnotationVersion };
        });
        var absent = TestData.Snapshot("reactivate", "sales");
        absent.Objects!.RemoveAll(o => o.Name == "orders");
        await app.ImportAsync(absent);
        await app.ImportAsync(original);
        app.Db(db =>
        {
            var obj = db.CatalogObjects.Single(o => o.Id == ids.Id);
            Assert.Equal(CatalogStatus.Active, obj.Status);
            Assert.Null(obj.RetiredAt);
            Assert.Equal("Conservee", obj.Description);
            Assert.Equal(ids.Version, obj.AnnotationVersion);
            return 0;
        });
    }

    [Fact]
    public async Task Relations_are_revalidated_in_same_transaction()
    {
        var interceptor = new RevalidationInterceptor();
        await using var app = await TestApp.StartAsync(configure: services => services.AddSingleton<IInterceptor>(interceptor));
        var original = TestData.Snapshot("same-tx", "sales");
        await app.ImportAsync(original);
        var relation = SeedRelation(app);
        var absent = TestData.Snapshot("same-tx", "sales");
        absent.Objects!.RemoveAll(o => o.Name == "orders");
        await app.ImportAsync(absent);
        Assert.Equal(RelationStatus.Orphaned, app.Db(db => db.BusinessRelations.Single(r => r.Id == relation).Status));
        interceptor.Reset();
        var result = await app.ImportAsync(original);
        Assert.Equal(1, result.GetProperty("counts").GetProperty("relationsRevalidated").GetInt32());
        Assert.Equal(RelationStatus.Valid, app.Db(db => db.BusinessRelations.Single(r => r.Id == relation).Status));
        Assert.True(interceptor.ObservedCommit);
        Assert.False(interceptor.SawOrphanedRelationAtCommit);
    }

    [Fact]
    public async Task Relation_stays_orphaned_if_column_still_missing()
    {
        await using var app = await TestApp.StartAsync();
        var original = TestData.Snapshot("missing-column", "sales");
        await app.ImportAsync(original);
        var relation = SeedRelation(app);
        var absent = TestData.Snapshot("missing-column", "sales");
        absent.Objects!.RemoveAll(o => o.Name == "orders");
        await app.ImportAsync(absent);
        var returned = TestData.Clone(original);
        var returnedOrders = returned.Objects!.Single(o => o.Name == "orders");
        returnedOrders.Columns!.RemoveAll(c => c.Name == "customer_id");
        returnedOrders.ForeignKeys = [];
        await app.ImportAsync(returned);
        var stored = app.Db(db => db.BusinessRelations.Single(r => r.Id == relation));
        Assert.Equal(RelationStatus.Orphaned, stored.Status);
        Assert.Contains(stored.OrphanReasons, x => x.StartsWith("column-retired:", StringComparison.Ordinal));
    }

    private static Guid SeedRelation(TestApp app) => app.Db(db =>
    {
        var from = db.CatalogObjects.Single(o => o.Name == "orders");
        var to = db.CatalogObjects.Single(o => o.Name == "customer");
        var relation = new BusinessRelationEntity
        {
            SourceId = from.SourceId, FromObjectId = from.Id, ToObjectId = to.Id, Name = "commande-client",
            Description = "Join metier", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            ColumnPairs =
            [
                new()
                {
                    Ordinal = 1,
                    FromColumnId = db.CatalogColumns.Single(c => c.ObjectId == from.Id && c.Name == "customer_id").Id,
                    ToColumnId = db.CatalogColumns.Single(c => c.ObjectId == to.Id && c.Name == "id").Id,
                },
            ],
        };
        db.BusinessRelations.Add(relation);
        db.SaveChanges();
        return relation.Id;
    });

    private sealed class RevalidationInterceptor : SaveChangesInterceptor
    {
        public bool ObservedCommit { get; private set; }
        public bool SawOrphanedRelationAtCommit { get; private set; }

        public void Reset()
        {
            ObservedCommit = false;
            SawOrphanedRelationAtCommit = false;
        }

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData,
            InterceptionResult<int> result) => Observe(eventData, result);

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Observe(eventData, result));

        private InterceptionResult<int> Observe(DbContextEventData eventData, InterceptionResult<int> result)
        {
            if (eventData.Context is CatalogDbContext db)
            {
                var relations = db.ChangeTracker.Entries<BusinessRelationEntity>().Select(e => e.Entity).ToList();
                ObservedCommit |= relations.Count > 0;
                if (relations.Count > 0)
                {
                    var objects = db.CatalogObjects.Local.Where(o => o.Id > 0).ToDictionary(o => o.Id);
                    var columns = db.CatalogColumns.Local.Where(c => c.Id > 0).ToDictionary(c => c.Id);
                    SawOrphanedRelationAtCommit |= relations.Any(r =>
                        r.Status == RelationStatus.Orphaned
                        && objects.TryGetValue(r.FromObjectId, out var from) && from.Status == CatalogStatus.Active
                        && objects.TryGetValue(r.ToObjectId, out var to) && to.Status == CatalogStatus.Active
                        && r.ColumnPairs.All(p => columns.TryGetValue(p.FromColumnId, out var fc)
                            && fc.Status == CatalogStatus.Active
                            && columns.TryGetValue(p.ToColumnId, out var tc) && tc.Status == CatalogStatus.Active));
                }
            }
            return result;
        }
    }

}
