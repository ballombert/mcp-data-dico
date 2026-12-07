using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DataDico.Shared.Catalog;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Source> Sources => Set<Source>();
    public DbSet<SourceAlias> SourceAliases => Set<SourceAlias>();
    public DbSet<CatalogObject> CatalogObjects => Set<CatalogObject>();
    public DbSet<CatalogColumn> CatalogColumns => Set<CatalogColumn>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // SQLite ne sait pas trier les DateTimeOffset natifs : stockage en ticks UTC.
        builder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
        builder.Properties<DateTimeOffset?>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Source>(e =>
        {
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.DisplayName).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Engine).HasMaxLength(20);
            e.Property(x => x.SecretRef).HasMaxLength(64);
            e.Property(x => x.Revision).IsConcurrencyToken();
            e.HasMany(x => x.Aliases).WithOne().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<SourceAlias>(e =>
        {
            e.HasIndex(x => x.ExternalKey).IsUnique();
            e.Property(x => x.ExternalKey).HasMaxLength(100);
        });
        b.Entity<CatalogObject>(e =>
        {
            e.HasIndex(x => new { x.SourceId, x.Schema, x.Name }).IsUnique();
            e.HasIndex(x => x.Name);
            e.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Columns).WithOne().HasForeignKey(x => x.ObjectId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Kind).HasMaxLength(10);
            e.Property(x => x.Status).HasMaxLength(10);
        });
        b.Entity<CatalogColumn>(e =>
        {
            e.HasIndex(x => new { x.ObjectId, x.Name }).IsUnique();
            e.HasIndex(x => x.Name);
            e.Property(x => x.Status).HasMaxLength(10);
        });
    }
}
