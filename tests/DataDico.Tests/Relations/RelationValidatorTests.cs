using DataDico.Features.Relations.BusinessRelations;
using DataDico.Shared.Catalog;
using DataDico.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Tests.Relations;

public class RelationValidatorTests
{
    [Fact]
    public async Task Pair_bounds_are_checked()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            await app.ImportAsync(TestData.Snapshot("bounds-key", "sales"));
            using var scope = app.Services.CreateScope();
            var validator = scope.ServiceProvider.GetRequiredService<RelationValidator>();
            var ids = app.Db(db => new
            {
                From = db.CatalogObjects.First(o => o.Name == "orders").Id,
                To = db.CatalogObjects.First(o => o.Name == "customer").Id,
                FC = db.CatalogColumns.First(c => c.Name == "customer_id").Id,
                TC = db.CatalogColumns.First(c => c.Name == "id").Id,
            });
            foreach (var count in new[] { 0, 32, 33 })
            {
                var request = new RelationRequest
                {
                    FromObjectId = ids.From, ToObjectId = ids.To, Description = "description",
                    ColumnPairs = Enumerable.Range(0, count)
                        .Select(_ => new RelationPairRequest(ids.FC, ids.TC)).ToList(),
                };
                var result = await validator.ValidateAsync(request, default);
                Assert.Equal(count == 33, result.Issues.Any(i => i.Code == "too-many-pairs"));
                Assert.Equal(count == 0, result.Issues.Any(i => i.Code == "required" && i.Path == "columnPairs"));
                Assert.Equal(count > 1, result.Issues.Any(i => i.Code == "duplicate-pair"));
            }
        }
    }

    [Fact]
    public async Task Cross_source_objects_are_rejected()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            await app.ImportAsync(TestData.Snapshot("one", "sales"));
            await app.ImportAsync(TestData.Snapshot("two", "crm"));
            var ids = app.Db(db =>
            {
                var from = db.CatalogObjects.Include(o => o.Columns).First(o => o.Schema == "sales" && o.Name == "orders");
                var to = db.CatalogObjects.Include(o => o.Columns).First(o => o.Schema == "crm" && o.Name == "customer");
                return new { From = from.Id, To = to.Id, FC = from.Columns.First().Id, TC = to.Columns.First().Id };
            });
            using var scope = app.Services.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<RelationValidator>().ValidateAsync(new()
            {
                FromObjectId = ids.From, ToObjectId = ids.To, Description = "description",
                ColumnPairs = [new(ids.FC, ids.TC)],
            }, default);
            Assert.Contains(result.Issues, i => i.Path == "toObjectId" && i.Code == "cross-source-relation");
        }
    }

    [Theory]
    [InlineData(2000, false)]
    [InlineData(2001, true)]
    public async Task Description_bounds_are_checked(int length, bool tooLong)
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var result = await app.Services.CreateScope().ServiceProvider.GetRequiredService<RelationValidator>()
                .ValidateAsync(new() { Description = new string('x', length), ColumnPairs = [] }, default);
            Assert.Equal(tooLong, result.Issues.Any(i => i.Path == "description" && i.Code == "too-long"));
        }
    }

    [Fact]
    public async Task Retired_object_is_rejected()
    {
        var app = await TestApp.StartAsync();
        await using (app)
        {
            var id = app.Db(db =>
            {
                var o = new CatalogObject
                {
                    SourceId = Guid.NewGuid(), Schema = "x", Name = "retired", Kind = "table", Status = CatalogStatus.Retired,
                    CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
                };
                db.Sources.Add(new Source { Id = o.SourceId, Key = "retired-source", DisplayName = "x", Engine = "mysql",
                    CreatedAt = o.CreatedAt, UpdatedAt = o.UpdatedAt });
                db.CatalogObjects.Add(o); db.SaveChanges(); return o.Id;
            });
            using var scope = app.Services.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<RelationValidator>().ValidateAsync(new()
            {
                FromObjectId = id, ToObjectId = id, Description = "description", ColumnPairs = [],
            }, default);
            Assert.Contains(result.Issues, i => i.Path == "fromObjectId" && i.Code == "object-retired");
        }
    }
}
