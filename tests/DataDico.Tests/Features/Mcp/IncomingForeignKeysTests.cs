using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Tests.Features.Mcp;

public class IncomingForeignKeysTests
{
    [Fact]
    public async Task Returns_only_foreign_keys_from_visible_objects()
    {
        await using var catalog = await IncomingCatalog.CreateAsync();

        var result = await IncomingForeignKeys.ForObjectsAsync(
            catalog.Db,
            catalog.SourceId,
            [catalog.TargetId],
            CancellationToken.None);

        var incoming = Assert.Single(result);
        Assert.Equal("s.visible", $"{incoming.FromSchema}.{incoming.FromName}");
        Assert.Equal(["source_id"], incoming.Columns);
        Assert.Equal(["id"], incoming.RelatedColumns);
    }

    private sealed class IncomingCatalog : IAsyncDisposable
    {
        private readonly string _dataDir;
        private IncomingCatalog(string dataDir, CatalogDbContext db)
        {
            _dataDir = dataDir;
            Db = db;
        }

        public CatalogDbContext Db { get; }
        public Guid SourceId { get; private set; }
        public long TargetId { get; private set; }

        public static async Task<IncomingCatalog> CreateAsync()
        {
            var dataDir = Directory.CreateTempSubdirectory("datadico-incoming-fks-").FullName;
            await CatalogSeed.InitializeAsync(dataDir, async db =>
            {
                var source = new Source
                {
                    Key = CatalogSeed.CrmKey,
                    DisplayName = "CRM",
                    Engine = "mysql",
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow,
                };
                db.Sources.Add(source);
                var target = Object(source.Id, "s", "target");
                var visible = Object(source.Id, "s", "visible");
                var ignored = Object(source.Id, "s", "ignored", true);
                visible.ForeignKeysJson = SnapshotJson.ToCanonical(new List<SnapshotForeignKey>
                {
                    new()
                    {
                        Name = "fk_visible",
                        Columns = ["source_id"],
                        ReferencedSchema = "s",
                        ReferencedObject = "target",
                        ReferencedColumns = ["id"],
                    },
                });
                ignored.ForeignKeysJson = visible.ForeignKeysJson;
                db.CatalogObjects.AddRange(target, visible, ignored);
                await db.SaveChangesAsync();
            });
            var database = new CatalogDatabase(dataDir);
            var options = new DbContextOptionsBuilder<CatalogDbContext>();
            database.Configure(options);
            var db = new CatalogDbContext(options.Options);
            var source = await db.Sources.SingleAsync();
            var target = await db.CatalogObjects.SingleAsync(item => item.Name == "target");
            return new IncomingCatalog(dataDir, db)
            {
                SourceId = source.Id,
                TargetId = target.Id,
            };
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(_dataDir, true);
        }

        private static CatalogObject Object(Guid sourceId, string schema, string name, bool ignored = false) =>
            new()
            {
                SourceId = sourceId,
                Schema = schema,
                Name = name,
                Kind = "table",
                Status = CatalogStatus.Active,
                IsIgnored = ignored,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            };
    }
}
