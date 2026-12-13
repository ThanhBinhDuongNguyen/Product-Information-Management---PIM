using Microsoft.EntityFrameworkCore;
using PIM.Domain;

namespace PIM.Infrastructure;

public sealed class PimDbContext(DbContextOptions<PimDbContext> options) : DbContext(options)
{
    public DbSet<CatalogFamily> CatalogFamilies => Set<CatalogFamily>();
    public DbSet<PackagingMeasurement> PackagingMeasurements=>Set<PackagingMeasurement>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVersion> ProductVersions => Set<ProductVersion>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<ChannelMapping> ChannelMappings => Set<ChannelMapping>();
    public DbSet<ApprovalRecord> ApprovalRecords => Set<ApprovalRecord>();
    public DbSet<FieldOwnershipPolicy> FieldOwnershipPolicies => Set<FieldOwnershipPolicy>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<ImportRow> ImportRows => Set<ImportRow>();
    public DbSet<ExceptionCase> ExceptionCases => Set<ExceptionCase>();
    public DbSet<ExportAttempt> ExportAttempts => Set<ExportAttempt>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<SourceAuthority> SourceAuthorities => Set<SourceAuthority>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<PackagingMeasurement>(e=>{e.HasKey(x=>x.Id);e.HasIndex(x=>new{x.ProductId,x.Context,x.Version}).IsUnique();e.HasOne<Product>().WithMany().HasForeignKey(x=>x.ProductId).OnDelete(DeleteBehavior.Restrict);});
        b.Entity<CatalogFamily>(e => { e.HasKey(x => x.Id); e.HasIndex(x => new { x.LegalEntityId, x.Code }).IsUnique(); });
        b.Entity<Product>().Property(x => x.Version).IsConcurrencyToken();
         b.Entity<MediaAsset>().Property(x => x.Version).IsConcurrencyToken();
         b.Entity<CatalogFamily>().Property(x => x.Version).IsConcurrencyToken();
         b.Entity<ChannelMapping>().Property(x => x.Version).IsConcurrencyToken();
         b.Entity<ExceptionCase>().Property(x => x.Version).IsConcurrencyToken();
         b.Entity<SourceAuthority>().Property(x => x.Version).IsConcurrencyToken();
         b.Entity<Product>(e =>
        {
            e.HasKey(x => x.Id); e.HasIndex(x => new { x.LegalEntityId, x.NormalizedSku }).IsUnique();
            e.Property(x => x.Status).HasConversion<string>();
            e.Property(x => x.AttributesJson).HasDefaultValue("{}");
            e.HasMany(x => x.Versions).WithOne().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Assets).WithOne().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.SetNull);
        });
        b.Entity<ProductVersion>(e => { e.HasKey(x => x.Id); e.HasIndex(x => new { x.ProductId, x.Version }).IsUnique(); });
        b.Entity<MediaAsset>(e => { e.HasKey(x => x.Id); e.HasIndex(x => new { x.LegalEntityId, x.Code }).IsUnique(); });
        b.Entity<Brand>(e => { e.HasKey(x => x.Id); e.HasIndex(x => new { x.LegalEntityId, x.Code }).IsUnique(); });
        b.Entity<ChannelMapping>(e =>
        {
            e.HasKey(x => x.Id); e.Property(x => x.Status).HasConversion<string>();
            e.HasIndex(x => new { x.LegalEntityId, x.Channel, x.ShopId, x.ListingId, x.VariantId, x.MappingVersion }).IsUnique();
        });
        b.Entity<ApprovalRecord>(e => { e.HasKey(x => x.Id); e.HasIndex(x => new { x.ProductId, x.ProductVersion }).IsUnique(); });
        b.Entity<FieldOwnershipPolicy>(e => { e.HasKey(x => x.Id); e.HasIndex(x => new { x.LegalEntityId, x.Field }).IsUnique(); });
        b.Entity<ImportBatch>(e => { e.HasKey(x => x.Id); e.Property(x => x.Status).HasConversion<string>(); e.HasIndex(x => new { x.LegalEntityId, x.ShopId, x.Checksum }).IsUnique(); e.HasMany(x => x.Rows).WithOne().HasForeignKey(x => x.ImportBatchId).OnDelete(DeleteBehavior.Cascade); });
        b.Entity<ImportRow>(e => { e.HasKey(x => x.Id); e.Property(x => x.Status).HasConversion<string>(); e.HasIndex(x => new { x.ImportBatchId, x.LineNumber }).IsUnique(); });
        b.Entity<ExceptionCase>(e => { e.HasKey(x => x.Id); e.Property(x => x.Status).HasConversion<string>(); });
        b.Entity<ExportAttempt>().Property(x=>x.Version).IsConcurrencyToken();
        b.Entity<ExportAttempt>(e => { e.HasKey(x => x.Id); e.Property(x => x.Status).HasConversion<string>(); e.HasIndex(x => new { x.LegalEntityId, x.ShopId, x.MappingId, x.ProductVersion, x.Status }).IsUnique(); });
        b.Entity<AuditLog>().HasKey(x => x.Id);
        b.Entity<IdempotencyRecord>(e => { e.HasKey(x => x.Id); e.HasIndex(x => new { x.Scope, x.Key }).IsUnique(); });
        b.Entity<OutboxMessage>().HasKey(x => x.Id);
        b.Entity<SourceAuthority>(e => { e.HasKey(x => x.Id); e.Property(x => x.Mode).HasConversion<string>(); e.Property(x => x.PendingMode).HasConversion<string>(); e.HasIndex(x => new { x.LegalEntityId, x.ShopId }).IsUnique(); });
    }
}
