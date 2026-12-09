using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DataDico.Shared.Catalog;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Source> Sources => Set<Source>();
    public DbSet<SourceAlias> SourceAliases => Set<SourceAlias>();
    public DbSet<CatalogObject> CatalogObjects => Set<CatalogObject>();
    public DbSet<CatalogColumn> CatalogColumns => Set<CatalogColumn>();
    public DbSet<BusinessRelationEntity> BusinessRelations => Set<BusinessRelationEntity>();
    public DbSet<BusinessRelationColumnEntity> BusinessRelationColumns => Set<BusinessRelationColumnEntity>();
    public DbSet<CatalogDomain> CatalogDomains => Set<CatalogDomain>();
    public DbSet<CatalogObjectDomain> CatalogObjectDomains => Set<CatalogObjectDomain>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // SQLite ne sait pas trier les DateTimeOffset natifs : stockage en ticks UTC.
        builder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
        builder.Properties<DateTimeOffset?>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDbFunction(typeof(CatalogText).GetMethod(nameof(CatalogText.Contains))!)
            .HasName("datadico_contains").IsBuiltIn();
        b.Entity<Source>(e =>
        {
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.DisplayName).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.DescriptionStatus).HasMaxLength(20).HasDefaultValue(Annotations.DescriptionStatus.Undocumented);
            e.Property(x => x.AnnotationVersion).HasDefaultValue(1L).IsConcurrencyToken();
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
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.DescriptionStatus).HasMaxLength(20).HasDefaultValue(Annotations.DescriptionStatus.Undocumented);
            e.Property(x => x.Domain).HasMaxLength(100);
            e.Property(x => x.AnnotationVersion).HasDefaultValue(1L).IsConcurrencyToken();
            e.HasIndex(x => new { x.SourceId, x.Domain });
            e.Property(x => x.IsIgnored).HasDefaultValue(false);
        });
        b.Entity<CatalogColumn>(e =>
        {
            e.HasIndex(x => new { x.ObjectId, x.Name }).IsUnique();
            e.HasIndex(x => x.Name);
            e.Property(x => x.Status).HasMaxLength(10);
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.DescriptionStatus).HasMaxLength(20).HasDefaultValue(Annotations.DescriptionStatus.Undocumented);
            e.Property(x => x.IsSensitive).HasDefaultValue(false);
            e.Property(x => x.EnumValuesJson).HasDefaultValue("[]");
            e.Property(x => x.AnnotationVersion).HasDefaultValue(1L).IsConcurrencyToken();
            e.Ignore(x => x.EnumValues);
        });
        b.Entity<CatalogDomain>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique();
            e.HasIndex(x => new { x.ParentId, x.Name }).IsUnique();
            e.Property(x => x.Key).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.Icon).HasMaxLength(100).IsRequired();
            e.Property(x => x.Color).HasMaxLength(7).IsRequired();
            e.Property(x => x.Version).HasDefaultValue(1L).IsConcurrencyToken();
            e.HasOne(x => x.Parent)
                .WithMany(x => x.Children)
                .HasForeignKey(x => x.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<CatalogObjectDomain>(e =>
        {
            e.HasKey(x => new { x.ObjectId, x.DomainId });
            e.HasOne(x => x.Object)
                .WithMany()
                .HasForeignKey(x => x.ObjectId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Domain)
                .WithMany()
                .HasForeignKey(x => x.DomainId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<BusinessRelationEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique();
            e.HasIndex(x => new { x.SourceId, x.Status });
            e.HasIndex(x => x.FromObjectId);
            e.HasIndex(x => x.ToObjectId);
            e.HasIndex(x => new { x.SourceId, x.Signature }).IsUnique();
            e.Property(x => x.Key).HasMaxLength(32);
            e.Property(x => x.Signature).HasMaxLength(1400);
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Status).HasMaxLength(10);
            e.Property(x => x.Version).HasDefaultValue(1L).IsConcurrencyToken();
            e.Property(x => x.OrphanReasonsJson).HasDefaultValue("[]");
            e.Ignore(x => x.OrphanReasons);
            e.HasMany(x => x.ColumnPairs).WithOne().HasForeignKey(x => x.RelationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Source>().WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<CatalogObject>().WithMany().HasForeignKey(x => x.FromObjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CatalogObject>().WithMany().HasForeignKey(x => x.ToObjectId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<BusinessRelationColumnEntity>(e =>
        {
            e.HasKey(x => new { x.RelationId, x.Ordinal });
            e.HasOne<CatalogColumn>().WithMany().HasForeignKey(x => x.FromColumnId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CatalogColumn>().WithMany().HasForeignKey(x => x.ToColumnId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
