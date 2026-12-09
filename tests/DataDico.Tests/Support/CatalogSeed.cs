using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Tests.Support;

public static class CatalogSeed
{
    public const string CrmKey = "3f6c2a9e-6f1b-4a77-9b1e-0c8f0f5d1a20";
    public const string ErpKey = "8fcd6b42-03bd-4a93-9322-12d2efbf0a18";
    public const string EmptyKey = "c5a8f60a-a0b6-4a2d-a05e-0d27db3dba47";

    public static async Task InitializeAsync(
        string dataDir,
        Func<CatalogDbContext, Task>? seed = null)
    {
        var database = new CatalogDatabase(dataDir);
        var options = new DbContextOptionsBuilder<CatalogDbContext>();
        database.Configure(options);
        await using var db = new CatalogDbContext(options.Options);
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
        if (seed is not null)
        {
            await seed(db);
            await db.SaveChangesAsync();
        }
    }

    public static Task AddDefaultAsync(CatalogDbContext db)
    {
        var createdAt = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
        var crm = new Source
        {
            Key = CrmKey,
            DisplayName = "CRM",
            Description = "Base commerciale : clients, commandes",
            DescriptionStatus = DescriptionStatus.Documented,
            Engine = "mysql",
            Host = "db.internal",
            Port = 3306,
            Database = "crm",
            Username = "crm_ro",
            SecretRef = "CRM_PWD",
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
            LastImportedAt = new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero),
        };
        var erp = new Source
        {
            Key = ErpKey,
            DisplayName = "ERP",
            Description = "Catalogue ERP importe hors ligne",
            DescriptionStatus = DescriptionStatus.Documented,
            Engine = "sqlserver",
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
            LastImportedAt = new DateTimeOffset(2026, 12, 7, 20, 0, 0, TimeSpan.Zero),
        };
        var empty = new Source
        {
            Key = EmptyKey,
            DisplayName = "Vide",
            Description = "Cette description ne doit pas etre exposee.",
            DescriptionStatus = DescriptionStatus.Undocumented,
            Engine = "mysql",
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };
        db.Sources.AddRange(crm, erp, empty);
        db.CatalogObjects.AddRange(
            Object(crm.Id, "dd_sales", "customers", isIgnored: false),
            Object(crm.Id, "dd_ref", "products", isIgnored: false),
            Object(crm.Id, "dd_secret", "ignored_objects", isIgnored: true),
            Object(crm.Id, "dd_old", "retired_objects", isIgnored: false, status: CatalogStatus.Retired),
            Object(erp.Id, "dbo", "employees", isIgnored: false));
        return Task.CompletedTask;
    }

    public static Task AddSourcesAsync(CatalogDbContext db, int count)
    {
        var createdAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        for (var index = 0; index < count; index++)
            db.Sources.Add(new Source
            {
                Key = $"{index + 1:D8}-0000-0000-0000-000000000000",
                DisplayName = $"Source-{index:D3}",
                Description = $"Description {index}",
                DescriptionStatus = DescriptionStatus.Documented,
                Engine = "mysql",
                CreatedAt = createdAt,
                UpdatedAt = createdAt,
            });
        return Task.CompletedTask;
    }

    public static Task AddSearchAsync(CatalogDbContext db)
    {
        var createdAt = new DateTimeOffset(2026, 12, 8, 5, 0, 0, TimeSpan.Zero);
        var crm = new Source
        {
            Key = CrmKey,
            DisplayName = "CRM",
            Description = "Base commerciale",
            DescriptionStatus = DescriptionStatus.Documented,
            Engine = "mysql",
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };
        var erp = new Source
        {
            Key = ErpKey,
            DisplayName = "ERP",
            Engine = "sqlserver",
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };
        db.Sources.AddRange(crm, erp);
        db.CatalogObjects.AddRange(
            SearchObject(
                crm.Id,
                "dd_sales",
                "orders",
                description: "Commandes clients",
                descriptionStatus: DescriptionStatus.Documented,
                domain: "Ventes",
                columnCount: 12),
            SearchObject(
                crm.Id,
                "dd_sales",
                "order_line",
                nativeComment: "Lignes de commande",
                columnCount: 4),
            SearchObject(
                crm.Id,
                "dd_sales",
                "customer",
                domain: "Ventes"),
            SearchObject(
                crm.Id,
                "dd_sales",
                "old_orders",
                description: "Anciennes commandes",
                descriptionStatus: DescriptionStatus.Documented,
                status: CatalogStatus.Retired),
            SearchObject(
                crm.Id,
                "dd_sales",
                "orders_tmp",
                description: "Commandes temporaires",
                descriptionStatus: DescriptionStatus.Documented,
                isIgnored: true),
            SearchObject(
                crm.Id,
                "dd_ref",
                "orders",
                description: "Commandes de reference",
                descriptionStatus: DescriptionStatus.Documented),
            SearchObject(
                erp.Id,
                "dbo",
                "Orders"),
            SearchObject(
                crm.Id,
                "dd_sales",
                "orders_view",
                kind: "view"));
        for (var index = 0; index < 120; index++)
            db.CatalogObjects.Add(SearchObject(
                crm.Id,
                "dd_bulk",
                $"t_{index:D3}",
                description: "lot",
                descriptionStatus: DescriptionStatus.Documented));
        return Task.CompletedTask;
    }

    private static CatalogObject Object(
        Guid sourceId,
        string schema,
        string name,
        bool isIgnored,
        string status = CatalogStatus.Active)
    {
        var now = new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero);
        return new CatalogObject
        {
            SourceId = sourceId,
            Schema = schema,
            Name = name,
            Kind = "table",
            Status = status,
            IsIgnored = isIgnored,
            CreatedAt = now,
            UpdatedAt = now,
            Columns =
            [
                new CatalogColumn
                {
                    Name = "id",
                    Ordinal = 1,
                    DataType = "integer",
                    NativeType = "integer",
                    Status = CatalogStatus.Active,
                },
            ],
        };
    }

    private static CatalogObject SearchObject(
        Guid sourceId,
        string schema,
        string name,
        string kind = "table",
        string status = CatalogStatus.Active,
        bool isIgnored = false,
        string? nativeComment = null,
        string? description = null,
        string descriptionStatus = DescriptionStatus.Undocumented,
        string? domain = null,
        int columnCount = 0)
    {
        var now = new DateTimeOffset(2026, 12, 8, 5, 0, 0, TimeSpan.Zero);
        return new CatalogObject
        {
            SourceId = sourceId,
            Schema = schema,
            Name = name,
            Kind = kind,
            Status = status,
            IsIgnored = isIgnored,
            NativeComment = nativeComment,
            Description = description,
            DescriptionStatus = descriptionStatus,
            Domain = domain,
            CreatedAt = now,
            UpdatedAt = now,
            Columns =
            [
                .. Enumerable.Range(1, columnCount).Select(ordinal => new CatalogColumn
                {
                    Name = $"column_{ordinal:D2}",
                    Ordinal = ordinal,
                    DataType = "integer",
                    NativeType = "integer",
                    Status = CatalogStatus.Active,
                }),
            ],
        };
    }
}
