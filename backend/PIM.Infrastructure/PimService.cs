using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PIM.Application;
using PIM.Domain;

namespace PIM.Infrastructure;

public sealed class ConflictException(string message) : Exception(message);
public sealed class HoldException(string code, IReadOnlyList<string> reasons) : Exception(string.Join(" ", reasons)) { public string Code { get; } = code; public IReadOnlyList<string> Reasons { get; } = reasons; }

public sealed partial class PimService(PimDbContext db, ICurrentActor actor)
{
    public async Task<IReadOnlyList<ProductDto>> ProductsAsync(string legalEntityId, CancellationToken ct)
    {
        actor.RequireLegalEntity(legalEntityId);
        var rows = await db.Products.AsNoTracking().Where(x => x.LegalEntityId == legalEntityId).OrderBy(x => x.Sku).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<ProductDto?> ProductAsync(Guid id, CancellationToken ct)
    {
        var row = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return null; actor.RequireLegalEntity(row.LegalEntityId); return ToDto(row);
    }

    public async Task<ProductDto> CreateProductAsync(ProductInput input, string idempotencyKey, CancellationToken ct)
    {
        actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin); actor.RequireLegalEntity(input.LegalEntityId);
        var canonical = input with { LegalEntityId = input.LegalEntityId.Trim(), Sku = input.Sku.Trim(), Uom = input.Uom.Trim().ToUpperInvariant(), BrandCode = input.BrandCode.Trim(), Gtin = input.Gtin?.Trim(), Currency = input.Currency?.Trim().ToUpperInvariant() };
        return await IdempotentAsync("product:create:" + canonical.LegalEntityId, idempotencyKey, canonical, async () =>
        {
            await EnsureWriterAsync(canonical.LegalEntityId, "SHOP-DEMO", ct);
            var values = JsonSerializer.SerializeToElement(canonical);
             foreach (var policy in await db.FieldOwnershipPolicies.Where(x => x.LegalEntityId == canonical.LegalEntityId).ToListAsync(ct)) {
                 var field = values.EnumerateObject().FirstOrDefault(x => x.Name.Equals(policy.Field, StringComparison.OrdinalIgnoreCase));
                 if (field.Equals(default(JsonProperty)) || field.Value.ValueKind == JsonValueKind.Null) continue;
                 var allowed = JsonSerializer.Deserialize<string[]>(policy.AllowedRolesJson) ?? [];
                 if (!actor.Roles.Contains(PimRoles.Admin) && !allowed.Any(actor.Roles.Contains)) throw new UnauthorizedAccessException("FIELD_DENIED:" + policy.Field);
             }
             Validate(canonical);
            await EnsureUniqueBarcodeAsync(FromInput(canonical), ct);
            await CatalogSchema.ValidateAsync(db, FromInput(canonical), false, ct);
            var product = FromInput(canonical); product.Id = Guid.NewGuid(); product.NormalizedSku = Normalize(canonical.Sku);
            db.Products.Add(product);await AddDeclaredPackagingAsync(product,canonical,ct); await VersionAndAuditAsync(product, "Product created", "Initial catalog draft", ct); await db.SaveChangesAsync(ct); return ToDto(product);
        }, ct);
    }

    public async Task<ProductDto?> UpdateProductAsync(Guid id, UpdateProductInput input, string idempotencyKey, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == id, ct); if (product is null) return null;
        actor.RequireLegalEntity(product.LegalEntityId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.CatalogApprover, PimRoles.Steward, PimRoles.Admin);
        return await IdempotentAsync("product:update:" + id, idempotencyKey, input, async () =>
        {
            if (product.Version != input.ExpectedVersion) throw new ConflictException("VERSION_CONFLICT");
            await EnsureWriterAsync(product.LegalEntityId, "SHOP-DEMO", ct); Validate(input.Product);
            if (product.LegalEntityId != input.Product.LegalEntityId) throw new ArgumentException("Cannot change legal entity.");
            if(input.Product.Sku.Trim()!=product.Sku)throw new ConflictException("SKU_IMMUTABLE: mã đã lưu không đổi hoặc tái sử dụng; tạo SKU mới khi cần.");
            if (product.Status == ProductStatus.Archived) throw new ConflictException("Archived SKU is read-only.");
            if (product.Uom != input.Product.Uom && (product.Status != ProductStatus.Draft || await db.ChannelMappings.AnyAsync(x => x.ProductId == id, ct) || await db.ExportAttempts.AnyAsync(x => x.ProductId == id, ct))) throw new ConflictException("Đổi đơn vị cần quy trình chuyển đổi được duyệt.");
            var before = JsonSerializer.SerializeToElement(ToDto(product));
            var after = JsonSerializer.SerializeToElement(input.Product);
            var policies = await db.FieldOwnershipPolicies.Where(x => x.LegalEntityId == product.LegalEntityId).ToListAsync(ct);
            foreach (var property in after.EnumerateObject())
            {
                var prior = before.EnumerateObject().FirstOrDefault(x => x.Name.Equals(property.Name, StringComparison.OrdinalIgnoreCase));
                if (prior.Equals(default(JsonProperty)) || prior.Value.ToString() == property.Value.ToString()) continue;
                var policy = policies.FirstOrDefault(x => x.Field.Equals(property.Name, StringComparison.OrdinalIgnoreCase));
                var allowed = policy is null ? new[] { PimRoles.CatalogEditor, PimRoles.Steward } : JsonSerializer.Deserialize<string[]>(policy.AllowedRolesJson) ?? [];
                if (!actor.Roles.Contains(PimRoles.Admin) && !allowed.Any(actor.Roles.Contains)) throw new UnauthorizedAccessException("FIELD_DENIED:" + property.Name);
            }
            await EnsureUniqueBarcodeAsync(FromInput(input.Product), ct, product.Id);
            await CatalogSchema.ValidateAsync(db, FromInput(input.Product), false, ct);
            Apply(product, input.Product); product.Version++; product.UpdatedAt = DateTimeOffset.UtcNow;await AddDeclaredPackagingAsync(product,input.Product,ct);
            if (product.Status is ProductStatus.Approved or ProductStatus.Exported) product.Status = ProductStatus.Draft;
            await VersionAndAuditAsync(product, "Product updated", input.Reason, ct); await db.SaveChangesAsync(ct); return ToDto(product);
        }, ct);
    }

    public async Task<ProductDto?> SubmitForReviewAsync(Guid id, int expectedVersion, string idempotencyKey, CancellationToken ct)
    {
        var product = await db.Products.Include(x => x.Assets).SingleOrDefaultAsync(x => x.Id == id, ct); if (product is null) return null;
        actor.RequireLegalEntity(product.LegalEntityId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin);
        return await IdempotentAsync("product:review:" + id, idempotencyKey, new { expectedVersion }, async () =>
        {
            await EnsureWriterAsync(product.LegalEntityId, "SHOP-DEMO", ct);
            if (product.Version != expectedVersion) throw new ConflictException("VERSION_CONFLICT");
            await EnsureUniqueBarcodeAsync(product, ct, product.Id);
            await CatalogSchema.ValidateAsync(db, product, true, ct);
            await RequirePackagingAsync(product,ct);
            var holds = GateErrors(product, true); if (holds.Count > 0) throw new HoldException("VALIDATION_ERROR", holds);
            if (product.Status is not (ProductStatus.Draft or ProductStatus.Enriched)) throw new ConflictException("Only Draft or Enriched products can be reviewed.");
            product.Status = ProductStatus.ReadyForReview; product.Version++; product.UpdatedAt = DateTimeOffset.UtcNow;
            await VersionAndAuditAsync(product, "Submitted for review", "Gate passed", ct); await db.SaveChangesAsync(ct); return ToDto(product);
        }, ct);
    }

    public async Task<ProductDto?> EnrichAsync(Guid id, int expectedVersion, string idempotencyKey, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == id, ct); if (product is null) return null;
        actor.RequireLegalEntity(product.LegalEntityId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin);
        return await IdempotentAsync("product:enrich:" + id, idempotencyKey, new { expectedVersion }, async () =>
        {
            await EnsureWriterAsync(product.LegalEntityId, "SHOP-DEMO", ct);
            if (product.Version != expectedVersion) throw new ConflictException("VERSION_CONFLICT");
            if (product.Status is not (ProductStatus.Draft or ProductStatus.ReadyForReview)) throw new ConflictException("Only Draft or ReadyForReview products can be enriched.");
            product.Status = ProductStatus.Enriched; product.Version++; product.UpdatedAt = DateTimeOffset.UtcNow;
            await VersionAndAuditAsync(product, "Enriched", "Enrichment started or returned for correction", ct); await db.SaveChangesAsync(ct); return ToDto(product);
        }, ct);
    }

    public async Task<ProductDto?> ApproveAsync(Guid id, int expectedVersion, IReadOnlyList<string> warnings, string idempotencyKey, CancellationToken ct)
    {
        var product = await db.Products.Include(x => x.Assets).SingleOrDefaultAsync(x => x.Id == id, ct); if (product is null) return null;
        actor.RequireLegalEntity(product.LegalEntityId); actor.RequireRole(PimRoles.CatalogApprover, PimRoles.Admin);
        return await IdempotentAsync("product:approve:" + id, idempotencyKey, new { expectedVersion, warnings }, async () =>
        {
            await EnsureWriterAsync(product.LegalEntityId, "SHOP-DEMO", ct);
            if (product.Version != expectedVersion) throw new ConflictException("VERSION_CONFLICT");
            if (product.Status != ProductStatus.ReadyForReview) throw new ConflictException("Only ReadyForReview can be approved.");
            // SQLite cannot translate DateTimeOffset ordering. The approval audit history is
            // small and remains correctly ordered in-process for the SQLite development store.
            var submission = (await db.AuditLogs.Where(x => x.ProductId == id && x.Action == "Submitted for review").ToListAsync(ct)).OrderByDescending(x => x.OccurredAt).FirstOrDefault();
            if (submission?.Actor == actor.UserId) throw new UnauthorizedAccessException("Maker and checker must be different users.");
            await EnsureUniqueBarcodeAsync(product, ct, product.Id);
            await CatalogSchema.ValidateAsync(db, product, true, ct);
            var lastApproval = (await db.ApprovalRecords.Where(x => x.ProductId == id).ToListAsync(ct)).OrderByDescending(x => x.ApprovedAt).FirstOrDefault();
             var edits = await db.AuditLogs.Where(x => x.ProductId == id && x.Actor == actor.UserId && (x.Action == "Product created" || x.Action == "Product updated" || x.Action == "Media changed")).ToListAsync(ct);
             if (edits.Any(x => lastApproval is null || x.OccurredAt > lastApproval.ApprovedAt)) throw new UnauthorizedAccessException("Người sửa không được duyệt phiên bản của chính mình.");
             await RequirePackagingAsync(product,ct);
            var holds = GateErrors(product, true); if (holds.Count > 0) throw new HoldException("VALIDATION_ERROR", holds);
             product.Status = ProductStatus.Approved; product.Version++; product.UpdatedAt = DateTimeOffset.UtcNow;
            db.ApprovalRecords.Add(new ApprovalRecord { Id = Guid.NewGuid(), ProductId = id, ProductVersion = product.Version, SubmittedBy = submission?.Actor ?? "unknown", ApprovedBy = actor.UserId, AcceptedWarningsJson = JsonSerializer.Serialize(warnings), ApprovedAt = DateTimeOffset.UtcNow });
            await VersionAndAuditAsync(product, "Approved", "Independent approval recorded", ct); await db.SaveChangesAsync(ct); return ToDto(product);
        }, ct);
    }

    public async Task<ProductDto?> ArchiveAsync(Guid id, int expectedVersion, string idempotencyKey, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == id, ct); if (product is null) return null;
        actor.RequireLegalEntity(product.LegalEntityId); actor.RequireRole(PimRoles.CatalogApprover, PimRoles.Admin);
        return await IdempotentAsync("product:archive:" + id, idempotencyKey, new { expectedVersion }, async () =>
        {
            await EnsureWriterAsync(product.LegalEntityId, "SHOP-DEMO", ct);
            if (product.Version != expectedVersion) throw new ConflictException("VERSION_CONFLICT"); product.Status = ProductStatus.Archived; product.Version++; product.UpdatedAt = DateTimeOffset.UtcNow;
            await VersionAndAuditAsync(product, "Archived", "SKU remains reserved", ct); await db.SaveChangesAsync(ct); return ToDto(product);
        }, ct);
    }

    public async Task<ChannelMapping> CreateMappingAsync(CreateMappingInput input, string idempotencyKey, CancellationToken ct)
    {
        actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin); actor.RequireLegalEntity(input.LegalEntityId); actor.RequireShop(input.ShopId);
        return await IdempotentAsync("mapping:create:" + input.LegalEntityId + ":" + input.ShopId, idempotencyKey, input, async () =>
        {
            await EnsureWriterAsync(input.LegalEntityId, input.ShopId, ct);
            var product = await db.Products.SingleOrDefaultAsync(x => x.Id == input.ProductId && x.LegalEntityId == input.LegalEntityId, ct) ?? throw new KeyNotFoundException();
            // SQLite cannot translate DateTimeOffset range comparisons. Restrict by the
            // business key in SQL, then evaluate the effective interval in the domain.
            var candidates = await db.ChannelMappings.Where(x => x.LegalEntityId == input.LegalEntityId && x.Channel == input.Channel && x.ShopId == input.ShopId && x.ListingId == input.ListingId && x.VariantId == input.VariantId && x.Status != MappingStatus.Withdrawn).ToListAsync(ct);
            var conflicting = candidates.Any(x => x.EffectiveUntil == null || x.EffectiveUntil > input.EffectiveAt);
            if (conflicting) throw new ConflictException("A listing variant already has an active mapping at this effective time.");
            var version = (await db.ChannelMappings.Where(x => x.LegalEntityId == input.LegalEntityId && x.Channel == input.Channel && x.ShopId == input.ShopId && x.ListingId == input.ListingId && x.VariantId == input.VariantId).Select(x => (int?)x.MappingVersion).MaxAsync(ct) ?? 0) + 1;
            var mapping = new ChannelMapping { Id = Guid.NewGuid(), LegalEntityId = input.LegalEntityId, ProductId = product.Id, Channel = input.Channel, ShopId = input.ShopId, ListingId = input.ListingId, VariantId = input.VariantId, MappingVersion = version, EffectiveAt = input.EffectiveAt, Status = MappingStatus.Active, Uom = input.Uom };
            db.ChannelMappings.Add(mapping); await AddAuditAsync(product.LegalEntityId, product.Id, "Mapping created", $"{input.Channel}/{input.ShopId}/{input.ListingId}", ct); await AddH03Async(mapping, product, ct); await db.SaveChangesAsync(ct); return mapping;
        }, ct);
    }

    public async Task<ChannelMapping?> SupersedeMappingAsync(SupersedeMappingInput input, string idempotencyKey, CancellationToken ct)
    {
        var old = await db.ChannelMappings.SingleOrDefaultAsync(x => x.Id == input.MappingId, ct); if (old is null) return null;
        actor.RequireLegalEntity(old.LegalEntityId); actor.RequireShop(old.ShopId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin);
        return await IdempotentAsync("mapping:supersede:" + old.Id, idempotencyKey, input, async () =>
        {
            if(await db.ExportAttempts.AnyAsync(x=>x.MappingId==old.Id&&x.Status==ExportStatus.WithdrawalPending,ct))throw new ConflictException("LISTING_WITHDRAWAL_PENDING");
            if (old.Version != input.ExpectedVersion || old.Status != MappingStatus.Active) throw new ConflictException("VERSION_CONFLICT"); await EnsureWriterAsync(old.LegalEntityId, old.ShopId, ct); if (input.EffectiveAt <= old.EffectiveAt) throw new ArgumentException("Replacement must be effective after current mapping.");
            old.EffectiveUntil = input.EffectiveAt; old.Status = MappingStatus.Superseded; old.Version++;
            var product = await db.Products.FindAsync([old.ProductId], ct) ?? throw new KeyNotFoundException(); await AddH03Async(old, product, ct); await AddAuditAsync(old.LegalEntityId, old.ProductId, "Mapping superseded", old.Id.ToString(), ct); await db.SaveChangesAsync(ct); return old;
        }, ct);
    }

    public async Task<ImportBatch> PreviewImportAsync(ImportPreviewInput input, string idempotencyKey, CancellationToken ct)
    {
        actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin); actor.RequireLegalEntity(input.LegalEntityId); actor.RequireShop(input.ShopId);
        return await IdempotentAsync("import:preview:" + input.LegalEntityId + ":" + input.ShopId, idempotencyKey, input, async () =>
        {
            var checksum = Hash(JsonSerializer.Serialize(input.Lines));
            var priorBatch = await db.ImportBatches.Include(x => x.Rows).SingleOrDefaultAsync(x => x.LegalEntityId == input.LegalEntityId && x.ShopId == input.ShopId && x.Checksum == checksum, ct);
            if (priorBatch is not null) return priorBatch;
            var batch = new ImportBatch { Id = Guid.NewGuid(), LegalEntityId = input.LegalEntityId, ShopId = input.ShopId, FileName = input.FileName, Checksum = Hash(JsonSerializer.Serialize(input.Lines)), CreatedBy = actor.UserId };
            var seen = new HashSet<string>();
            foreach (var line in input.Lines)
            {
                ImportLineInput? rawLine; try { rawLine = JsonSerializer.Deserialize<ImportLineInput>(line.RawJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); } catch (JsonException) { throw new ArgumentException("Invalid import rawJson."); }
                if (rawLine is null || rawLine.Sku != line.Sku || rawLine.Name != line.Name || rawLine.Family != line.Family) throw new ArgumentException("Raw import row does not match preview fields.");
                var sku = Normalize(line.Sku); var error = string.IsNullOrWhiteSpace(sku) || string.IsNullOrWhiteSpace(line.Name) || string.IsNullOrWhiteSpace(line.Family) ? "sku, name and family are required" : !seen.Add(sku) ? "duplicate SKU in file" : null;
                var current = error is null ? await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.LegalEntityId == input.LegalEntityId && x.NormalizedSku == sku, ct) : null;
                if (error is null && current is not null && !line.ExpectedVersion.HasValue) error = "Expected version required for updates";
                if (error is null && line.ExpectedVersion.HasValue && current is not null && current.Version != line.ExpectedVersion) error = "stale product version";
                batch.Rows.Add(new ImportRow { Id = Guid.NewGuid(), LineNumber = line.LineNumber, RawJson = line.RawJson, NormalizedSku = sku, ExpectedVersion = line.ExpectedVersion, Status = error is null ? (current is null ? ImportRowStatus.Accepted : ImportRowStatus.Pending) : ImportRowStatus.Rejected, Error = error });
            }
            db.ImportBatches.Add(batch);
            return batch;
        }, ct);
    }

    public async Task<ImportBatch?> CommitImportAsync(Guid batchId, string idempotencyKey, CancellationToken ct)
    {
        var batch = await db.ImportBatches.Include(x => x.Rows).SingleOrDefaultAsync(x => x.Id == batchId, ct); if (batch is null) return null;
        actor.RequireLegalEntity(batch.LegalEntityId); actor.RequireShop(batch.ShopId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin);
        return await IdempotentAsync("import:commit:" + batchId, idempotencyKey, new { batchId }, async () =>
        {
            if (batch.Status != ImportStatus.Previewed) return batch; await EnsureWriterAsync(batch.LegalEntityId, batch.ShopId, ct);
            foreach (var row in batch.Rows.Where(x => x.Status is ImportRowStatus.Accepted or ImportRowStatus.Pending))
            {
                // Preview rows are accepted from the API in camelCase. Keep the persisted
                // raw payload portable across callers rather than depending on a serializer default.
                var raw = JsonSerializer.Deserialize<ImportLineInput>(row.RawJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new ArgumentException("Invalid preview row.");
                var product = await db.Products.SingleOrDefaultAsync(x => x.LegalEntityId == batch.LegalEntityId && x.NormalizedSku == row.NormalizedSku, ct);
                if (product is null) { product = FromInput(new ProductInput(batch.LegalEntityId, raw.Sku, raw.Name!, raw.Family!, "EA", "unassigned", null, null, null, null, null, null, null, null, null, null, null, null, null, null, null)); product.Id = Guid.NewGuid(); product.NormalizedSku = row.NormalizedSku!; db.Products.Add(product); await VersionAndAuditAsync(product, "Imported product", $"Batch {batch.Id}", ct); row.Status = ImportRowStatus.Accepted; }
                else if (row.ExpectedVersion.HasValue && product.Version != row.ExpectedVersion) { row.Status = ImportRowStatus.Rejected; row.Error = "stale product version"; }
                else { if (row.ExpectedVersion is null) { row.Status = ImportRowStatus.Rejected; row.Error = "Expected version required for updates"; continue; } if (product.Status == ProductStatus.Archived) { row.Status = ImportRowStatus.Rejected; row.Error = "Archived SKU is read-only"; continue; } product.Status = ProductStatus.Draft; product.Name = raw.Name ?? product.Name; product.Family = raw.Family ?? product.Family; product.Version++; product.UpdatedAt = DateTimeOffset.UtcNow; await VersionAndAuditAsync(product, "Imported patch", $"Batch {batch.Id}", ct); row.Status = ImportRowStatus.Accepted; }
            }
            batch.Status = batch.Rows.Any(x => x.Status == ImportRowStatus.Rejected) ? ImportStatus.CommittedWithErrors : ImportStatus.Committed; await AddAuditAsync(batch.LegalEntityId, null, "Import committed", batch.Id.ToString(), ct); await db.SaveChangesAsync(ct); return batch;
        }, ct);
    }

    public async Task<ExportAttempt> ExportAsync(ExportInput input, string idempotencyKey, CancellationToken ct)
    {
        actor.RequireLegalEntity(input.LegalEntityId); actor.RequireShop(input.ShopId); actor.RequireRole(PimRoles.CatalogApprover, PimRoles.Admin);
        return await IdempotentAsync("export:" + input.ProductId + ":" + input.MappingId, idempotencyKey, input, async () =>
        {
            var product = await db.Products.Include(x => x.Assets).SingleOrDefaultAsync(x => x.Id == input.ProductId && x.LegalEntityId == input.LegalEntityId, ct) ?? throw new KeyNotFoundException();
            var mapping = await db.ChannelMappings.SingleOrDefaultAsync(x => x.Id == input.MappingId && x.ShopId == input.ShopId && x.LegalEntityId == input.LegalEntityId && x.ProductId == input.ProductId && x.Status == MappingStatus.Active, ct) ?? throw new KeyNotFoundException();
            await EnsureWriterAsync(product.LegalEntityId, input.ShopId, ct);
            if(await db.ExportAttempts.AnyAsync(x=>x.MappingId==mapping.Id&&x.Status==ExportStatus.WithdrawalPending,ct))throw new ConflictException("LISTING_WITHDRAWAL_PENDING");
            if (product.Version != input.ExpectedProductVersion) throw new ConflictException("VERSION_CONFLICT");
            await EnsureUniqueBarcodeAsync(product, ct, product.Id);
            await CatalogSchema.ValidateAsync(db, product, true, ct);
            await RequirePackagingAsync(product,ct);
            var holds = GateErrors(product, true); if (holds.Count > 0) throw new HoldException("VALIDATION_ERROR", holds);
            if (product.Status is not (ProductStatus.Approved or ProductStatus.Exported)) throw new HoldException("VALIDATION_ERROR", ["Product must be Approved before export."]);
            var approvedVersion = await db.ApprovalRecords.Where(x => x.ProductId == product.Id).MaxAsync(x => (int?)x.ProductVersion, ct) ?? product.Version;
            var existingAttempt = await db.ExportAttempts.SingleOrDefaultAsync(x => x.MappingId == mapping.Id && x.ProductVersion == approvedVersion && x.Status != ExportStatus.Blocked, ct);
            if (existingAttempt is not null) return existingAttempt;
            var attempt = new ExportAttempt { Id = Guid.NewGuid(), LegalEntityId = input.LegalEntityId, ShopId = input.ShopId, ProductId = product.Id, MappingId = mapping.Id, ProductVersion = approvedVersion, Status = ExportStatus.Exported, Evidence = "CSV generated; publication evidence required" };
            var measured=(await db.PackagingMeasurements.AsNoTracking().Where(x=>x.ProductId==product.Id).ToListAsync(ct)).GroupBy(x=>x.Context).Select(g=>g.MaxBy(x=>x.Version)!).ToArray();
            var familySchema=await db.CatalogFamilies.AsNoTracking().SingleAsync(x=>x.LegalEntityId==product.LegalEntityId&&x.Code==product.Family,ct);
            attempt.CsvContent = ExportCsv.Build(ToDto(product), mapping, approvedVersion, product.Assets.Where(x => !x.RightsRevoked && x.Content is { Length: > 0 } && (x.RightsEffectiveUntil is null || x.RightsEffectiveUntil > DateTimeOffset.UtcNow)),measured,familySchema.Version,familySchema.RulesJson);
            db.ExportAttempts.Add(attempt); product.Status = ProductStatus.Exported; product.Version++; await AddAuditAsync(product.LegalEntityId, product.Id, "Export generated", attempt.Id.ToString(), ct); await db.SaveChangesAsync(ct); return attempt;
        }, ct);
    }

    public async Task<ExportAttempt?> AddPublicationEvidenceAsync(Guid id, string evidence, string idempotencyKey, CancellationToken ct)
    {
        var item = await db.ExportAttempts.SingleOrDefaultAsync(x => x.Id == id, ct); if (item is null) return null; actor.RequireLegalEntity(item.LegalEntityId); actor.RequireShop(item.ShopId); actor.RequireRole(PimRoles.CatalogApprover, PimRoles.Admin);
        return await IdempotentAsync("export:evidence:" + id, idempotencyKey, new { evidence }, async () => { if (string.IsNullOrWhiteSpace(evidence)) throw new ArgumentException("Publication evidence is required."); if (item.Status != ExportStatus.Exported) throw new ConflictException("Only exported attempts can receive evidence."); item.Status = ExportStatus.PublishedExternal;item.Version++; item.Evidence = evidence; await AddAuditAsync(item.LegalEntityId, item.ProductId, "Publication evidence", evidence, ct); await db.SaveChangesAsync(ct); return item; }, ct);
    }

    public async Task<SourceAuthority> SwitchSourceAsync(SourceSwitchInput input, string idempotencyKey, CancellationToken ct)
    {
        actor.RequireRole(PimRoles.Admin); actor.RequireLegalEntity(input.LegalEntityId); actor.RequireShop(input.ShopId);
        return await IdempotentAsync("source:switch:" + input.LegalEntityId + ":" + input.ShopId, idempotencyKey, input, async () =>
        {
            var source = await db.SourceAuthorities.SingleAsync(x => x.LegalEntityId == input.LegalEntityId && x.ShopId == input.ShopId, ct);
            if (source.Version != input.ExpectedVersion) throw new ConflictException("VERSION_CONFLICT");
            if (input.TargetMode == SourceMode.Frozen || string.IsNullOrWhiteSpace(input.Checkpoint) || input.Checkpoint.Length < 10) throw new ArgumentException("Cần checkpoint đối chiếu và nguồn đích hợp lệ.");
            if (source.PendingMode.HasValue) throw new ConflictException("Đang chờ checker xác nhận.");
            source.Mode = SourceMode.Frozen; source.PendingMode = input.TargetMode; source.RequestedBy = actor.UserId; source.Checkpoint = input.Checkpoint; source.Version++; await AddAuditAsync(input.LegalEntityId, null, "Source switched", input.TargetMode.ToString(), ct); await db.SaveChangesAsync(ct); return source;
        }, ct);
    }

    public async Task AddAuditAsync(string legalEntityId, Guid? productId, string action, string detail, CancellationToken ct) => await db.AuditLogs.AddAsync(new AuditLog { Id = Guid.NewGuid(), LegalEntityId = legalEntityId, ProductId = productId, Actor = actor.UserId, Action = action, Detail = detail }, ct);
    private async Task VersionAndAuditAsync(Product product, string action, string reason, CancellationToken ct) { db.ProductVersions.Add(new ProductVersion { Id = Guid.NewGuid(), ProductId = product.Id, Version = product.Version, SnapshotJson = JsonSerializer.Serialize(ToDto(product)), CreatedBy = actor.UserId, Reason = reason }); await AddAuditAsync(product.LegalEntityId, product.Id, action, reason, ct); }
    public async Task PublishMappingAsync(ChannelMapping mapping, CancellationToken ct) { var product = await db.Products.FindAsync([mapping.ProductId], ct) ?? throw new KeyNotFoundException(); await AddH03Async(mapping, product, ct); }
    private async Task AddH03Async(ChannelMapping mapping, Product product, CancellationToken ct)
    {
        static string Utc(DateTimeOffset value) => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'");
        var payload = new { messageId = Guid.NewGuid().ToString(), contractId = "H03", schemaVersion = 2, kind = "EVENT", source = "PIM", target = "OMS", legalEntityId = mapping.LegalEntityId, correlationId = Guid.NewGuid().ToString(), occurredAt = Utc(DateTimeOffset.UtcNow), recordedAt = Utc(DateTimeOffset.UtcNow), idempotencyKey = $"h03:{mapping.Id}:{mapping.MappingVersion}:{mapping.Status}", data = new { legalEntityId = mapping.LegalEntityId, channel = mapping.Channel.ToUpperInvariant(), shopId = mapping.ShopId, listingId = mapping.ListingId, variantId = mapping.VariantId, skuId = product.Id.ToString(), mappingVersion = mapping.MappingVersion, effectiveAt = Utc(mapping.EffectiveAt), status = mapping.Status == MappingStatus.Active ? "ACTIVE" : "WITHDRAWN", uom = mapping.Uom } };
        await db.OutboxMessages.AddAsync(new OutboxMessage { Id = Guid.NewGuid(), Type = "H03.ListingMappingPublished", Scope = mapping.LegalEntityId + ":" + mapping.ShopId, PayloadJson = JsonSerializer.Serialize(payload) }, ct);
    }
    public Task RequireWriterAsync(string legal, string shop, CancellationToken ct) => EnsureWriterAsync(legal, shop, ct);
    public async Task ValidateAssetAsync(string legal, Guid? productId, string code, string label, string mime, long size, CancellationToken ct) {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(label) || size < 0 || size > 5_000_000 || mime is not ("image/png" or "image/jpeg" or "image/webp")) throw new ArgumentException("Invalid media metadata.");
        if (productId.HasValue && !await db.Products.AnyAsync(x => x.Id == productId && x.LegalEntityId == legal, ct)) throw new ArgumentException("Sản phẩm không thuộc pháp nhân.");
    }
    public async Task MediaChangedAsync(Guid? productId, string reason, CancellationToken ct) {
        if (!productId.HasValue) return; var product = await db.Products.FindAsync([productId.Value], ct); if (product is null) return;
        product.Version++; product.UpdatedAt = DateTimeOffset.UtcNow; if (product.Status is ProductStatus.Approved or ProductStatus.Exported or ProductStatus.ReadyForReview) product.Status = ProductStatus.Draft;
        await VersionAndAuditAsync(product, "Media changed", reason, ct);
    }
    private async Task EnsureWriterAsync(string legalEntityId, string shopId, CancellationToken ct) { var source = await db.SourceAuthorities.SingleOrDefaultAsync(x => x.LegalEntityId == legalEntityId && x.ShopId == shopId, ct); if (source?.Mode is SourceMode.Connected or SourceMode.Frozen) throw new ConflictException("SOURCE_STALE");if(source is not null)source.Version++; }
    private async Task<T> IdempotentAsync<T>(string scope,string key,object payload,Func<Task<T>> action,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(key))throw new ArgumentException("Idempotency-Key is required.");var hash=Hash(JsonSerializer.Serialize(payload));
        await using var transaction=await db.Database.BeginTransactionAsync(ct);
        var prior=await db.IdempotencyRecords.SingleOrDefaultAsync(x=>x.Scope==scope&&x.Key==key,ct);
        if(prior is not null){if(prior.PayloadHash!=hash)throw new ConflictException("IDEMPOTENCY_CONFLICT");return JsonSerializer.Deserialize<T>(prior.ResponseJson)!;}
        try{
            var result=await action();db.IdempotencyRecords.Add(new IdempotencyRecord{Id=Guid.NewGuid(),Scope=scope,Key=key,PayloadHash=hash,StatusCode=200,ResponseJson=JsonSerializer.Serialize(result)});await db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);return result;
        }catch(DbUpdateException){await transaction.RollbackAsync(ct);db.ChangeTracker.Clear();var concurrent=await db.IdempotencyRecords.SingleOrDefaultAsync(x=>x.Scope==scope&&x.Key==key,ct);if(concurrent is not null&&concurrent.PayloadHash==hash)return JsonSerializer.Deserialize<T>(concurrent.ResponseJson)!;throw new ConflictException("CONCURRENT_UPDATE: tải lại hoặc retry đúng command key.");}
    }
    private async Task EnsureUniqueBarcodeAsync(Product product, CancellationToken ct, Guid? exceptId = null)
    {
        if (string.IsNullOrWhiteSpace(product.Gtin)) return;
        var gtin = product.Gtin.Trim();
        if (await db.Products.AnyAsync(x => x.LegalEntityId == product.LegalEntityId && x.Id != exceptId && x.Gtin != null && x.Gtin.Trim() == gtin && x.Uom == product.Uom, ct))
            throw new ConflictException("Barcode đã được dùng bởi SKU khác trong cùng pháp nhân và đơn vị tính.");
    }

    private static Product FromInput(ProductInput x) => new() { LegalEntityId = x.LegalEntityId.Trim(), Sku = x.Sku.Trim(), Name = x.Name.Trim(), Family = x.Family.Trim(), Uom = x.Uom.Trim().ToUpperInvariant(), BrandCode = x.BrandCode.Trim(), Gtin = x.Gtin?.Trim(), NetWeight = x.NetWeight, GrossWeight = x.GrossWeight, Length = x.Length, Width = x.Width, Height = x.Height, CountryOfOrigin = x.CountryOfOrigin?.Trim(), WarrantyMonths = x.WarrantyMonths, ReturnPolicy = x.ReturnPolicy?.Trim(), ContactEmail = x.ContactEmail?.Trim(), Currency = x.Currency?.Trim().ToUpperInvariant(), CostMinor = x.CostMinor, SalePriceMinor = x.SalePriceMinor, SellerFeeRate = x.SellerFeeRate, VoucherFundingMinor = x.VoucherFundingMinor, MinimumMarginRate = x.MinimumMarginRate, OtherCostsMinor = x.OtherCostsMinor, AttributesJson = JsonSerializer.Serialize(x.Attributes ?? new Dictionary<string,string>()) };
    private static void Apply(Product p, ProductInput x) { var replacement = FromInput(x); p.Sku = replacement.Sku; p.NormalizedSku = Normalize(x.Sku); p.Name = replacement.Name; p.Family = replacement.Family; p.Uom = replacement.Uom; p.BrandCode = replacement.BrandCode; p.Gtin = replacement.Gtin; p.NetWeight = replacement.NetWeight; p.GrossWeight = replacement.GrossWeight; p.Length = replacement.Length; p.Width = replacement.Width; p.Height = replacement.Height; p.CountryOfOrigin = replacement.CountryOfOrigin; p.WarrantyMonths = replacement.WarrantyMonths; p.ReturnPolicy = replacement.ReturnPolicy; p.ContactEmail = replacement.ContactEmail; p.Currency = replacement.Currency; p.CostMinor = replacement.CostMinor; p.SalePriceMinor = replacement.SalePriceMinor; p.SellerFeeRate = replacement.SellerFeeRate; p.VoucherFundingMinor = replacement.VoucherFundingMinor; p.AttributesJson = replacement.AttributesJson; p.MinimumMarginRate = replacement.MinimumMarginRate; p.OtherCostsMinor = replacement.OtherCostsMinor; }
    private static ProductDto ToDto(Product x) => new(x.Id, x.LegalEntityId, x.Sku, x.Name, x.Family, x.Uom, x.BrandCode, x.Status, x.Version, x.Gtin, x.NetWeight, x.GrossWeight, x.Length, x.Width, x.Height, x.CountryOfOrigin, x.WarrantyMonths, x.ReturnPolicy, x.ContactEmail, x.Currency, x.CostMinor, x.SalePriceMinor, x.SellerFeeRate, x.VoucherFundingMinor, CatalogSchema.ReadAttributes(x.AttributesJson), x.MinimumMarginRate, x.OtherCostsMinor);
    private static string Normalize(string value) => string.Concat(value.Trim().ToUpperInvariant().Where(char.IsLetterOrDigit));
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static void Validate(ProductInput x) { var errors = GateErrors(FromInput(x), false); if (errors.Count > 0) throw new ArgumentException(string.Join(" ", errors)); }
    private static List<string> GateErrors(Product p, bool export)
    {
        var errors = new List<string>(); if (string.IsNullOrWhiteSpace(p.Sku)) errors.Add("SKU is required."); if (string.IsNullOrWhiteSpace(p.Name)) errors.Add("Product name is required."); if (p.Uom is not ("EA" or "KG" or "SET")) errors.Add("UOM is invalid."); if (!string.IsNullOrEmpty(p.Gtin) && !ValidGtin(p.Gtin)) errors.Add("GTIN check digit is invalid."); if (p.NetWeight < 0 || p.GrossWeight < 0 || (p.NetWeight.HasValue && p.GrossWeight.HasValue && p.GrossWeight < p.NetWeight)) errors.Add("Gross weight must be greater than or equal to net weight."); if ((new decimal?[] { p.Length, p.Width, p.Height }).Any(v => v.HasValue && v <= 0)) errors.Add("Dimensions must be positive."); if (p.SellerFeeRate is < 0 or > 1) errors.Add("Seller fee rate must be from 0 to 1."); if (p.CostMinor.HasValue && p.SalePriceMinor.HasValue && p.SellerFeeRate.HasValue && (decimal)p.SalePriceMinor.Value - (p.VoucherFundingMinor ?? 0) - decimal.Round(((decimal)p.SalePriceMinor.Value - (p.VoucherFundingMinor ?? 0)) * p.SellerFeeRate.Value, 0, MidpointRounding.AwayFromZero) - p.CostMinor.Value < 0) errors.Add("Price is below floor after fees and vouchers.");
        if (p.MinimumMarginRate is < 0 or > 1 || p.OtherCostsMinor < 0) errors.Add("Invalid margin policy or variable costs.");
        if (p.SalePriceMinor.HasValue && p.CostMinor.HasValue && p.SellerFeeRate.HasValue && p.MinimumMarginRate.HasValue && p.OtherCostsMinor.HasValue) { decimal net = (decimal)p.SalePriceMinor.Value - (p.VoucherFundingMinor ?? 0); decimal contribution = net - decimal.Round(net * p.SellerFeeRate.Value, 0, MidpointRounding.AwayFromZero) - p.CostMinor.Value - p.OtherCostsMinor.Value; if (net <= 0 || contribution / net < p.MinimumMarginRate.Value) errors.Add("Margin is below the confirmed minimum."); }
        if (p.CostMinor < 0 || p.SalePriceMinor < 0 || p.VoucherFundingMinor < 0) errors.Add("Money cannot be negative.");
        if (export) { if (p.CostMinor is null || p.SalePriceMinor is null || p.SellerFeeRate is null || p.VoucherFundingMinor is null || string.IsNullOrWhiteSpace(p.Currency) || p.MinimumMarginRate is null || p.OtherCostsMinor is null) errors.Add("Thiếu dữ liệu giá: cần xác nhận tiền tệ, giá vốn, giá bán, phí, voucher, chi phí khác và biên tối thiểu."); if (string.IsNullOrWhiteSpace(p.Gtin)) errors.Add("GTIN is required for export."); if (!p.NetWeight.HasValue || !p.GrossWeight.HasValue || !p.Length.HasValue || !p.Width.HasValue || !p.Height.HasValue) errors.Add("Package measurements are required for export."); if (string.IsNullOrWhiteSpace(p.CountryOfOrigin) || string.IsNullOrWhiteSpace(p.ReturnPolicy) || string.IsNullOrWhiteSpace(p.ContactEmail)) errors.Add("Compliance origin, return policy and contact are required for export."); if (!p.Assets.Any(x => x.IsMain && x.Content is { Length: > 0 } && ImageValidation.IsValid(x.Content) && !x.RightsRevoked && (x.RightsEffectiveUntil is null || x.RightsEffectiveUntil > DateTimeOffset.UtcNow))) errors.Add("Cần file ảnh đại diện thực tế còn quyền sử dụng; metadata/placeholder chưa đủ để xuất."); }
        return errors;
    }
    private static bool ValidGtin(string value) { if (!System.Text.RegularExpressions.Regex.IsMatch(value, "^(?:\\d{8}|\\d{12,14})$")) return false; var digits = value.Select(c => c - '0').ToArray(); var expected = digits[^1]; var total = digits[..^1].Reverse().Select((d, i) => d * (i % 2 == 0 ? 3 : 1)).Sum(); return (10 - total % 10) % 10 == expected; }
}
