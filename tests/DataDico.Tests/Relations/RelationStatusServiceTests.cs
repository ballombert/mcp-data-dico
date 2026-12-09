using DataDico.Shared.Catalog;
using DataDico.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DataDico.Tests.Relations;

public class RelationStatusServiceTests
{
    [Theory]
    [InlineData(true, false, "from-object-retired")]
    [InlineData(false, true, "column-retired:")]
    public async Task Retired_catalog_elements_orphan_relation(bool retireObject, bool retireColumn, string reason)
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            await app.ImportAsync(TestData.Snapshot("status-key", "sales"));
            var ids = app.Db(db =>
            {
                var from = db.CatalogObjects.Single(o => o.Name == "orders");
                var to = db.CatalogObjects.Single(o => o.Name == "customer");
                var fc = db.CatalogColumns.Single(c => c.ObjectId == from.Id && c.Name == "customer_id");
                var tc = db.CatalogColumns.Single(c => c.ObjectId == to.Id && c.Name == "id");
                var relation = new BusinessRelationEntity
                {
                    SourceId = from.SourceId, FromObjectId = from.Id, ToObjectId = to.Id, Description = "test",
                    CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
                    ColumnPairs = [new() { Ordinal = 1, FromColumnId = fc.Id, ToColumnId = tc.Id }],
                };
                db.BusinessRelations.Add(relation);
                db.SaveChanges();
                return new { Relation = relation.Id, From = from.Id, Column = fc.Id };
            });
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
                if (retireObject) db.CatalogObjects.Single(o => o.Id == ids.From).Status = CatalogStatus.Retired;
                if (retireColumn) db.CatalogColumns.Single(c => c.Id == ids.Column).Status = CatalogStatus.Retired;
                await scope.ServiceProvider.GetRequiredService<RelationStatusService>().RecomputeAsync([ids.Relation], default);
                await db.SaveChangesAsync();
            }
            var relation = app.Db(db => db.BusinessRelations.Single(r => r.Id == ids.Relation));
            Assert.Equal(RelationStatus.Orphaned, relation.Status);
            Assert.Contains(relation.OrphanReasons, x => x.StartsWith(reason, StringComparison.Ordinal));
        }
    }
}
