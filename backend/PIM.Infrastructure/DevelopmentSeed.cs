using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PIM.Application;
using PIM.Domain;

namespace PIM.Infrastructure;

public static class DevelopmentSeed
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default, bool seedDemo = true)
    {
        var db = services.GetRequiredService<PimDbContext>();
        // Keep a consistent local backup before applying additive schema changes.
         var settings = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(db.Database.GetConnectionString());
         if (!string.IsNullOrEmpty(settings.DataSource) && settings.DataSource != ":memory:" && File.Exists(settings.DataSource) && (await db.Database.GetPendingMigrationsAsync(ct)).Any()) {
             var directory = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settings.DataSource))!, ".backups");
             Directory.CreateDirectory(directory);
             var backupPath = Path.Combine(directory, Path.GetFileNameWithoutExtension(settings.DataSource) + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..8] + ".db");
             await using var source = new Microsoft.Data.Sqlite.SqliteConnection(settings.ConnectionString);
             await using var backup = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = backupPath }.ConnectionString);
             await source.OpenAsync(ct); await backup.OpenAsync(ct); source.BackupDatabase(backup);
         }
         await db.Database.MigrateAsync(ct);
        if (!seedDemo || await db.Products.AnyAsync(ct)) return;
        const string legal = "DEMO-ENTITY"; const string shop = "SHOP-DEMO";
        var product = new Product { Id = Guid.Parse("98fb597c-ee72-4709-a7fd-6a0d0934e242"), LegalEntityId = legal, Sku = "Bluetooth Speaker S400_23", NormalizedSku = "BLUETOOTHSPEAKERS40023", Name = "Bluetooth Speaker S400", Family = "Consumer Electronics", Uom = "EA", BrandCode = "techtrend", Status = ProductStatus.Enriched, Version = 2, Gtin = "0194253847625", NetWeight = .82m, GrossWeight = 1.1m, Length = 24, Width = 11, Height = 9, CountryOfOrigin = "Vietnam", ReturnPolicy = "30-day return", ContactEmail = "support@nexus.local", LegacyPriceRaw = "cost=34.5,salePrice=69.9,currency/scale unknown" };
        db.Products.Add(product);
        db.MediaAssets.Add(new MediaAsset { Id = Guid.Parse("f0000000-0000-0000-0000-000000000001"), LegalEntityId = legal, ProductId = product.Id, Code = "speaker-main", Label = "Asset for Bluetooth Speaker S400", MimeType = "image/jpeg", SizeBytes = 320450, Checksum = "demo-speaker", IsMain = true });
        db.Brands.AddRange(new Brand { Id = Guid.NewGuid(), LegalEntityId = legal, Code = "techtrend", Label = "TechTrend" }, new Brand { Id = Guid.NewGuid(), LegalEntityId = legal, Code = "glowcare", Label = "GlowCare" });
        db.ChannelMappings.Add(new ChannelMapping { Id = Guid.Parse("f0000000-0000-0000-0000-000000000002"), LegalEntityId = legal, ProductId = product.Id, Channel = "TIKTOK", ShopId = shop, ListingId = "LIST-S400", VariantId = "VAR-S400-23", MappingVersion = 1, EffectiveAt = DateTimeOffset.Parse("2026-11-16T08:00:00Z"), Uom = "EA" });
        db.FieldOwnershipPolicies.AddRange(new FieldOwnershipPolicy { Id = Guid.NewGuid(), LegalEntityId = legal, Field = "salePriceMinor", OwnerRole = PimRoles.CatalogApprover, AllowedRolesJson = "[\"CatalogApprover\"]", SourceSystemsJson = "[\"PIM\"]" }, new FieldOwnershipPolicy { Id = Guid.NewGuid(), LegalEntityId = legal, Field = "grossWeight", OwnerRole = "Warehouse", AllowedRolesJson = "[\"CatalogEditor\",\"Warehouse\"]", SourceSystemsJson = "[\"PIM\",\"WMS\"]" });
        db.SourceAuthorities.Add(new SourceAuthority { Id = Guid.NewGuid(), LegalEntityId = legal, ShopId = shop, Mode = SourceMode.Standalone, Version = 1, Checkpoint = "seed" });
        db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), LegalEntityId = legal, ProductId = product.Id, Actor = "seed", Action = "Seed imported", Detail = "Legacy json-server identifiers preserved" });
        await db.SaveChangesAsync(ct);
    }
}
