using Microsoft.EntityFrameworkCore;
using PIM.Domain;
using System.Text.Json;

namespace PIM.Infrastructure;

public static class UiDemoSeed
{
    public static async Task InitializeAsync(PimDbContext db)
    {
        const string marker = "ui-demo-v1";
        if (await db.AuditLogs.AnyAsync(x => x.Actor == marker)) return;
        var now = DateTimeOffset.UtcNow;
        const string legal = "DEMO-ENTITY";
        (string Sku, string Name, long Price, long Cost)[] catalog =
        [
        ("DEMO-EAR-001", "Tai nghe Nexus Air", 349000L, 199000L),
        ("DEMO-HOM-014", "Den ban Lumi", 459000L, 260000L),
        ("DEMO-CBL-008", "Cap USB-C 1m", 99000L, 45000L),
        ("DEMO-SPK-004", "Loa Bluetooth S400", 699000L, 390000L),
        ("DEMO-KBD-005", "Ban phim Compact", 890000L, 510000L),
        ("DEMO-MSE-006", "Chuot Wireless", 249000L, 130000L),
        ("DEMO-HUB-007", "Hub USB-C 6 cong", 549000L, 300000L),
        ("DEMO-PWB-009", "Pin du phong 10000", 399000L, 220000L),
        ("DEMO-CAM-010", "Webcam Full HD", 599000L, 340000L),
        ("DEMO-STD-011", "Gia do laptop", 299000L, 160000L),
        ("DEMO-CHR-012", "Sac nhanh 30W", 329000L, 180000L),
        ("DEMO-BAG-013", "Tui chong soc laptop", 199000L, 90000L),
        ];
        foreach (var brand in new[] { ("demo-nexus", "Nexus Audio"), ("demo-lumi", "Lumi Home"), ("demo-connect", "Connect Accessories") })
            if (!await db.Brands.AnyAsync(x => x.LegalEntityId == legal && x.Code == brand.Item1))
                db.Brands.Add(new Brand { Id = Guid.NewGuid(), LegalEntityId = legal, Code = brand.Item1, Label = brand.Item2, Description = "UI DEMO - fictional local catalog" });
        var statuses = new[] { ProductStatus.Draft, ProductStatus.Enriched, ProductStatus.ReadyForReview, ProductStatus.Approved, ProductStatus.Exported, ProductStatus.Archived };
        for (var i = 0; i < catalog.Length; i++)
        {
            var item = catalog[i];
            var product = new Product { Id = Guid.NewGuid(), LegalEntityId = legal, Sku = item.Sku, NormalizedSku = item.Sku.Replace("-", ""), Name = item.Name,
                Family = i % 2 == 0 ? "Electronics" : "Accessories", BrandCode = new[] { "demo-nexus", "demo-lumi", "demo-connect" }[i % 3],
                Uom = "EA", Status = statuses[i % statuses.Length], Currency = "VND", CostMinor = item.Cost, SalePriceMinor = item.Price,
                NetWeight = i % 6 == 0 ? null : .3m, GrossWeight = i % 6 == 0 ? null : .5m,
                Length = 20, Width = 12, Height = 5, CountryOfOrigin = "Vietnam", WarrantyMonths = 12,
                ReturnPolicy = "30 days - UI demo only", ContactEmail = "demo@example.invalid", CreatedAt = now.AddDays(-i), UpdatedAt = now };
            if (await db.Products.AnyAsync(x => x.LegalEntityId == legal && x.NormalizedSku == product.NormalizedSku)) continue;
            db.Products.Add(product);
            db.ProductVersions.Add(new ProductVersion { Id = Guid.NewGuid(), ProductId = product.Id, Version = 1, SnapshotJson = JsonSerializer.Serialize(product), CreatedBy = marker, Reason = "Fictional UI demo", CreatedAt = now });
            db.MediaAssets.Add(new MediaAsset { Id = Guid.NewGuid(), LegalEntityId = legal, ProductId = product.Id, Code = item.Sku.ToLowerInvariant(), Label = item.Name + " - demo placeholder", MimeType = "image/svg+xml", SizeBytes = 0, Checksum = item.Sku, IsMain = true });
            foreach (var channel in new[] { "TIKTOK", "SHOPEE" })
            {
                var mapping = new ChannelMapping { Id = Guid.NewGuid(), LegalEntityId = legal, ProductId = product.Id, Channel = channel, ShopId = "SHOP-DEMO", ListingId = "DEMO-LIST-" + i, VariantId = item.Sku, MappingVersion = 1, EffectiveAt = now.AddDays(-30), Uom = "EA" };
                db.ChannelMappings.Add(mapping);
                if (product.Status == ProductStatus.Exported)
                    db.ExportAttempts.Add(new ExportAttempt { Id = Guid.NewGuid(), LegalEntityId = legal, ShopId = "SHOP-DEMO", ProductId = product.Id, MappingId = mapping.Id, ProductVersion = 1, Status = ExportStatus.Exported, Evidence = "UI DEMO: local export, no external publishing", CreatedAt = now });
            }
            if (product.Status is ProductStatus.Approved or ProductStatus.Exported)
                db.ApprovalRecords.Add(new ApprovalRecord { Id = Guid.NewGuid(), ProductId = product.Id, ProductVersion = 1, SubmittedBy = "editor", ApprovedBy = "approver", ApprovedAt = now, AcceptedWarningsJson = "[]" });
            if (i % 3 == 0)
                db.ExceptionCases.Add(new ExceptionCase { Id = Guid.NewGuid(), LegalEntityId = legal, ProductId = product.Id, OwnerRole = "CatalogEditor", ReasonCode = "DEMO_MISSING_WEIGHT", Evidence = "UI DEMO: missing packaging evidence", Status = ExceptionStatus.Open });
        }
        var batch = new ImportBatch { Id = Guid.NewGuid(), LegalEntityId = legal, ShopId = "SHOP-DEMO", FileName = "ui-demo-v1.csv", Checksum = marker, Status = ImportStatus.CommittedWithErrors, CreatedBy = marker, CreatedAt = now };
        batch.Rows.Add(new ImportRow { Id = Guid.NewGuid(), ImportBatchId = batch.Id, LineNumber = 2, Status = ImportRowStatus.Accepted, RawJson = "{\"sku\":\"DEMO-EAR-001\"}", NormalizedSku = "DEMOEAR001" });
        batch.Rows.Add(new ImportRow { Id = Guid.NewGuid(), ImportBatchId = batch.Id, LineNumber = 3, Status = ImportRowStatus.Rejected, RawJson = "{}", Error = "UI DEMO: missing SKU" });
        db.ImportBatches.Add(batch);
        db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), LegalEntityId = legal, Actor = marker, Action = "DemoDataSeeded", Detail = "12 fictional products; never overwrite existing records", OccurredAt = now });
        await db.SaveChangesAsync();
    }
}
