using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PIM.Application;
using PIM.Domain;
using PIM.Infrastructure;

namespace PIM.Api.Controllers;
[ApiController, Route("api/pim")]
public sealed class CatalogController(PimService service, PimDbContext db, ICurrentActor actor) : ControllerBase
{
    [HttpGet("families")]
    public async Task<IActionResult> Families(string legalEntityId, CancellationToken ct) {
        actor.RequireLegalEntity(legalEntityId);
        return Ok((await db.CatalogFamilies.AsNoTracking().Where(x => x.LegalEntityId == legalEntityId).ToListAsync(ct)).Select(x => new { x.Id, x.Code, x.Label, x.Version, attributes = JsonSerializer.Deserialize<AttributeRule[]>(x.RulesJson, CatalogSchema.Json) }));
    }
    [HttpPut("families/{code}")]
    public async Task<IActionResult> Family(string code, FamilyInput input, CancellationToken ct) {
        actor.RequireLegalEntity(input.LegalEntityId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin);
        await service.RequireWriterAsync(input.LegalEntityId, "SHOP-DEMO", ct);
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(input.Label)) throw new ArgumentException("Mã và tên nhóm là bắt buộc.");
        if (input.Attributes.Any(x => !System.Text.RegularExpressions.Regex.IsMatch(x.Code, "^[a-zA-Z][a-zA-Z0-9_]{0,63}$") || string.IsNullOrWhiteSpace(x.Label) || x.Type is not ("text" or "number" or "enum")) || input.Attributes.Select(x => x.Code).Distinct().Count() != input.Attributes.Count) throw new ArgumentException("Thuộc tính trùng mã hoặc sai kiểu.");
        if (input.Attributes.Any(x => x.Type == "enum" && (x.Options is null || x.Options.Length == 0))) throw new ArgumentException("Thuộc tính lựa chọn cần có giá trị cho phép.");
        var row = await db.CatalogFamilies.SingleOrDefaultAsync(x => x.LegalEntityId == input.LegalEntityId && x.Code == code, ct);
        if ((row?.Version ?? 0) != input.ExpectedVersion) throw new ConflictException("VERSION_CONFLICT");
        if (row is not null && await db.Products.AnyAsync(x => x.LegalEntityId == input.LegalEntityId && x.Family == code, ct)) {
            var old = JsonSerializer.Deserialize<AttributeRule[]>(row.RulesJson, CatalogSchema.Json) ?? [];
            if (old.Any(x => !input.Attributes.Any(y => y.Code == x.Code && y.Type == x.Type && y.Unit == x.Unit))) throw new ConflictException("Đổi kiểu, đơn vị hoặc xóa thuộc tính đang dùng cần kế hoạch di trú.");
        }
        if (row is null) { row = new CatalogFamily { Id = Guid.NewGuid(), LegalEntityId = input.LegalEntityId, Code = code }; db.CatalogFamilies.Add(row); }
        else row.Version++;
        row.Label = input.Label.Trim(); row.RulesJson = JsonSerializer.Serialize(input.Attributes, CatalogSchema.Json);
        await service.AddAuditAsync(input.LegalEntityId, null, "Family schema saved", code, ct);
        await db.SaveChangesAsync(ct); return Ok(new { row.Code, row.Version });
    }

    [HttpPost("price-quote")]
    public IActionResult Quote(PriceQuoteInput input) => Ok(PriceQuote.Evaluate(input));

    [HttpPost("assets/upload"), RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> Upload([FromForm] AssetUpload input, CancellationToken ct) {
        actor.RequireLegalEntity(input.LegalEntityId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin);
        await service.RequireWriterAsync(input.LegalEntityId, "SHOP-DEMO", ct);
        if (input.File.Length is <= 0 or > 5_000_000) throw new ArgumentException("Ảnh cần nhỏ hơn 5 MB.");
        using var buffer = new MemoryStream(); await input.File.CopyToAsync(buffer, ct); var bytes = buffer.ToArray();
        var mime = bytes.Length >= 8 && bytes.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) ? "image/png"
            : bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255 ? "image/jpeg"
            : bytes.Length >= 12 && System.Text.Encoding.ASCII.GetString(bytes,0,4) == "RIFF" && System.Text.Encoding.ASCII.GetString(bytes,8,4) == "WEBP" ? "image/webp" : null;
        if (mime is null) throw new ArgumentException("Chỉ nhận ảnh PNG, JPEG hoặc WebP hợp lệ.");
        await service.ValidateAssetAsync(input.LegalEntityId, input.ProductId, input.Code, input.Label, mime, bytes.Length, ct);
        var asset = new MediaAsset { Id = Guid.NewGuid(), LegalEntityId = input.LegalEntityId, ProductId = input.ProductId, Code = input.Code.Trim(), Label = input.Label.Trim(), MimeType = mime, SizeBytes = bytes.Length, Checksum = Convert.ToHexString(SHA256.HashData(bytes)), IsMain = input.IsMain, Content = bytes, FileName = Path.GetFileName(input.File.FileName) };
        if (asset.IsMain) await ClearMain(asset, ct);
        db.MediaAssets.Add(asset); await service.MediaChangedAsync(asset.ProductId, "Asset uploaded", ct); await service.AddAuditAsync(asset.LegalEntityId, asset.ProductId, "Asset uploaded", asset.Code, ct); await db.SaveChangesAsync(ct); return Created($"assets/{asset.Id}", asset);
    }
    [HttpGet("assets/{id:guid}/content")]
    public async Task<IActionResult> Content(Guid id, CancellationToken ct) {
        var asset = await db.MediaAssets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (asset is null) return NotFound(); actor.RequireLegalEntity(asset.LegalEntityId);
        if (asset.RightsRevoked || asset.Content is null || asset.RightsEffectiveUntil <= DateTimeOffset.UtcNow) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff"; Response.Headers.CacheControl = "private, no-store";
        return File(asset.Content, asset.MimeType);
    }
    [HttpPatch("assets/{id:guid}")]
    public async Task<IActionResult> UpdateAsset(Guid id, AssetUpdate input, CancellationToken ct) {
        var asset = await db.MediaAssets.SingleOrDefaultAsync(x => x.Id == id, ct); if (asset is null) return NotFound();
        actor.RequireLegalEntity(asset.LegalEntityId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin);
        await service.RequireWriterAsync(asset.LegalEntityId, "SHOP-DEMO", ct);
        if (asset.Version != input.ExpectedVersion) throw new ConflictException("VERSION_CONFLICT");
        if (asset.RightsRevoked) throw new ConflictException("Asset đã thu hồi quyền không thể tái sử dụng.");
        await service.ValidateAssetAsync(asset.LegalEntityId, input.ProductId, asset.Code, input.Label, asset.MimeType, asset.SizeBytes, ct);
        var oldProduct = asset.ProductId; asset.ProductId = input.ProductId; asset.Label = input.Label.Trim(); asset.IsMain = input.IsMain; asset.Version++;
        if (asset.IsMain) await ClearMain(asset, ct);
        await service.MediaChangedAsync(asset.ProductId, "Asset updated", ct); if (oldProduct != asset.ProductId) await service.MediaChangedAsync(oldProduct, "Asset unlinked", ct);
        await service.AddAuditAsync(asset.LegalEntityId, asset.ProductId, "Asset updated", asset.Code, ct); await db.SaveChangesAsync(ct); return Ok(asset);
    }
    async Task ClearMain(MediaAsset asset, CancellationToken ct) {
        if (asset.ProductId is null) throw new ArgumentException("Ảnh đại diện phải gắn sản phẩm.");
        foreach (var old in await db.MediaAssets.Where(x => x.ProductId == asset.ProductId && x.Id != asset.Id && x.IsMain).ToListAsync(ct)) { old.IsMain = false; old.Version++; }
    }

    [HttpPatch("brands/{id:guid}")]
    public async Task<IActionResult> Brand(Guid id, BrandInput input, CancellationToken ct) {
        var brand = await db.Brands.SingleOrDefaultAsync(x => x.Id == id, ct); if (brand is null) return NotFound();
        actor.RequireLegalEntity(brand.LegalEntityId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin);
        await service.RequireWriterAsync(brand.LegalEntityId, "SHOP-DEMO", ct);
        if (input.LegalEntityId != brand.LegalEntityId || input.Code != brand.Code) throw new ArgumentException("Mã thương hiệu bất biến.");
        if (string.IsNullOrWhiteSpace(input.Label)) throw new ArgumentException("Tên thương hiệu bắt buộc.");
        brand.Label = input.Label.Trim(); brand.Description = input.Description; brand.Website = input.Website;
        await service.AddAuditAsync(brand.LegalEntityId, null, "Brand updated", brand.Code, ct); await db.SaveChangesAsync(ct); return Ok(brand);
    }
    [HttpPost("mappings/{id:guid}/replace")]
    public async Task<IActionResult> Replace(Guid id, ReplaceMappingInput input, CancellationToken ct) {
        var old = await db.ChannelMappings.SingleOrDefaultAsync(x => x.Id == id, ct); if (old is null) return NotFound();
        actor.RequireLegalEntity(old.LegalEntityId); actor.RequireShop(old.ShopId); actor.RequireRole(PimRoles.CatalogEditor, PimRoles.Admin);
        await service.RequireWriterAsync(old.LegalEntityId, old.ShopId, ct);
        if (old.Status != MappingStatus.Active || old.Version != input.ExpectedVersion) throw new ConflictException("VERSION_CONFLICT");
        if (old.LegalEntityId != input.LegalEntityId || old.ShopId != input.ShopId || old.ListingId != input.ListingId || old.VariantId != input.VariantId || old.Channel != input.Channel) throw new ArgumentException("Replacement must preserve external listing/variant key.");
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == input.ProductId && x.LegalEntityId == old.LegalEntityId, ct);
        if (product is null) return NotFound();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var effective = DateTimeOffset.UtcNow; old.EffectiveUntil = effective; old.Status = MappingStatus.Superseded; old.Version++;
        var replacement = new ChannelMapping { Id = Guid.NewGuid(), LegalEntityId = old.LegalEntityId, ProductId = product.Id, Channel = old.Channel, ShopId = old.ShopId, ListingId = old.ListingId, VariantId = old.VariantId, MappingVersion = old.MappingVersion + 1, EffectiveAt = effective, Uom = product.Uom };
        db.ChannelMappings.Add(replacement);
        await service.PublishMappingAsync(old, ct); await service.PublishMappingAsync(replacement, ct);
        await service.AddAuditAsync(old.LegalEntityId, old.ProductId, "Mapping replaced", replacement.Id.ToString(), ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return Ok(replacement);
    }
    [HttpGet("exports/{id:guid}/csv")]
    public async Task<IActionResult> DownloadExport(Guid id, CancellationToken ct) {
        var attempt = await db.ExportAttempts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct); if (attempt is null) return NotFound();
        actor.RequireLegalEntity(attempt.LegalEntityId); actor.RequireShop(attempt.ShopId);
        if (attempt.CsvContent is not null) return File(System.Text.Encoding.UTF8.GetBytes(attempt.CsvContent), "text/csv;charset=utf-8", "pim-export-" + attempt.Id + ".csv");
        var version = await db.ProductVersions.AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == attempt.ProductId && x.Version == attempt.ProductVersion, ct);
        var mapping = await db.ChannelMappings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == attempt.MappingId, ct);
        if (version is null || mapping is null) return Conflict(new { detail = "Không có snapshot gốc; không xuất lại bằng dữ liệu hiện tại." });
        var product = JsonSerializer.Deserialize<ProductDto>(version.SnapshotJson);
        if (product is null) return NotFound();
        static string Cell(object? value) { var text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? ""; if (text.Length > 0 && "=+-@\t\r".Contains(text[0])) text = "'" + text; return "\"" + text.Replace("\"", "\"\"") + "\""; }
        var csv = "\uFEFFsku,name,currency,salePriceMinor,shop,channel,listingId,variantId,productVersion,mappingVersion\r\n" + string.Join(",", new object?[] { product.Sku, product.Name, product.Currency, product.SalePriceMinor, attempt.ShopId, mapping.Channel, mapping.ListingId, mapping.VariantId, attempt.ProductVersion, mapping.MappingVersion }.Select(Cell));
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv;charset=utf-8", "pim-export-" + attempt.Id + ".csv");
    }
    [HttpPost("sources/confirm")]
    public async Task<IActionResult> ConfirmSource(ConfirmSourceInput input, CancellationToken ct) {
        actor.RequireLegalEntity(input.LegalEntityId); actor.RequireShop(input.ShopId); actor.RequireRole(PimRoles.CatalogApprover, PimRoles.Admin);
        var source = await db.SourceAuthorities.SingleOrDefaultAsync(x => x.LegalEntityId == input.LegalEntityId && x.ShopId == input.ShopId, ct);
        if (source is null) return NotFound();
        if (source.Version != input.ExpectedVersion || source.PendingMode is null || source.Mode != SourceMode.Frozen) throw new ConflictException("VERSION_CONFLICT");
        if (source.RequestedBy == actor.UserId) throw new UnauthorizedAccessException("Maker and checker must be different users.");
        source.Mode = source.PendingMode.Value; source.PendingMode = null; source.Version++;
        await service.AddAuditAsync(input.LegalEntityId, null, "Source confirmed", source.Mode + ":" + source.Checkpoint, ct);
        await db.SaveChangesAsync(ct); return Ok(source);
    }
    [HttpGet("sources")]
    public async Task<IActionResult> Sources(string legalEntityId, CancellationToken ct) { actor.RequireLegalEntity(legalEntityId); return Ok(await db.SourceAuthorities.AsNoTracking().Where(x => x.LegalEntityId == legalEntityId && actor.Shops.Contains(x.ShopId)).ToListAsync(ct)); }
}
public sealed record FamilyInput(string LegalEntityId, string Label, int ExpectedVersion, IReadOnlyList<AttributeRule> Attributes);
public sealed record AssetUpdate(string Label, Guid? ProductId, bool IsMain, int ExpectedVersion);
public sealed class AssetUpload {
    public string LegalEntityId { get; set; } = ""; public Guid? ProductId { get; set; }
    public string Code { get; set; } = ""; public string Label { get; set; } = ""; public bool IsMain { get; set; }
    public IFormFile File { get; set; } = null!;
}

public sealed record ReplaceMappingInput(string LegalEntityId, string ShopId, Guid ProductId, string Channel, string ListingId, string VariantId, int ExpectedVersion);
public sealed record ConfirmSourceInput(string LegalEntityId, string ShopId, int ExpectedVersion);
