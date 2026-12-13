namespace PIM.Domain;

public enum ProductStatus { Draft, Enriched, ReadyForReview, Approved, Exported, Archived }
public enum MappingStatus { Active, Withdrawn, Superseded }
public enum ImportStatus { Previewed, Committed, CommittedWithErrors }
public enum ImportRowStatus { Accepted, Duplicate, Rejected, Pending }
public enum ExceptionStatus { Open, WaitingExternal, PendingApproval, Closed, Ignored }
public enum ExportStatus { Previewed, Blocked, Exported, PublishedExternal, Withdrawn, WithdrawalPending }
public enum SourceMode { Standalone, Connected, Frozen }

public sealed class CatalogFamily
{
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public string Code { get; set; } = "";
    public string Label { get; set; } = "";
    public string RulesJson { get; set; } = "[]";
    public int Version { get; set; } = 1;
}

public sealed class Product
{
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public string Sku { get; set; } = "";
    public string NormalizedSku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Family { get; set; } = "";
    public string Uom { get; set; } = "EA";
    public string BrandCode { get; set; } = "unassigned";
    public ProductStatus Status { get; set; } = ProductStatus.Draft;
    public int Version { get; set; } = 1;
    public string? Gtin { get; set; }
    public decimal? NetWeight { get; set; }
    public decimal? GrossWeight { get; set; }
    public decimal? Length { get; set; }
    public decimal? Width { get; set; }
    public decimal? Height { get; set; }
    public string DimensionUnit { get; set; } = "CM";
    public string? CountryOfOrigin { get; set; }
    public int? WarrantyMonths { get; set; }
    public string? ReturnPolicy { get; set; }
    public string? ContactEmail { get; set; }
    public string? Currency { get; set; }
    public long? CostMinor { get; set; }
    public long? SalePriceMinor { get; set; }
    public decimal? SellerFeeRate { get; set; }
    public long? VoucherFundingMinor { get; set; }
    public decimal? MinimumMarginRate { get; set; }
    public long? OtherCostsMinor { get; set; }
    public string AttributesJson { get; set; } = "{}";
    public string? LegacyPriceRaw { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<ProductVersion> Versions { get; set; } = [];
    public List<MediaAsset> Assets { get; set; } = [];
}

public sealed class ProductVersion
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public int Version { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Reason { get; set; } = "";
}

public sealed class MediaAsset
{
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public Guid? ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Label { get; set; } = "";
    public string MimeType { get; set; } = "";
    public long SizeBytes { get; set; }
    public string Checksum { get; set; } = "";
    public bool IsMain { get; set; }
    public bool RightsRevoked { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public byte[]? Content { get; set; }
    public string? FileName { get; set; }
    public int Version { get; set; } = 1;
    public DateTimeOffset? RightsEffectiveUntil { get; set; }
}

public sealed class Brand
{
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public string Code { get; set; } = "";
    public string Label { get; set; } = "";
    public string? Description { get; set; }
    public string? Website { get; set; }
}

public sealed class ChannelMapping
{
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public Guid ProductId { get; set; }
    public string Channel { get; set; } = "";
    public string ShopId { get; set; } = "";
    public string ListingId { get; set; } = "";
    public string VariantId { get; set; } = "";
    public int MappingVersion { get; set; }
    public DateTimeOffset EffectiveAt { get; set; }
    public DateTimeOffset? EffectiveUntil { get; set; }
    public MappingStatus Status { get; set; } = MappingStatus.Active;
    public string Uom { get; set; } = "EA";
    public int Version { get; set; } = 1;
}

public sealed class ApprovalRecord
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public int ProductVersion { get; set; }
    public string ApprovedBy { get; set; } = "";
    public string SubmittedBy { get; set; } = "";
    public string AcceptedWarningsJson { get; set; } = "[]";
    public DateTimeOffset ApprovedAt { get; set; }
}

public sealed class FieldOwnershipPolicy
{
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public string Field { get; set; } = "";
    public string OwnerRole { get; set; } = "";
    public string AllowedRolesJson { get; set; } = "[]";
    public string SourceSystemsJson { get; set; } = "[]";
    public int Version { get; set; } = 1;
}

public sealed class ImportBatch
{
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public string ShopId { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Checksum { get; set; } = "";
    public ImportStatus Status { get; set; } = ImportStatus.Previewed;
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<ImportRow> Rows { get; set; } = [];
}

public sealed class ImportRow
{
    public Guid Id { get; set; }
    public Guid ImportBatchId { get; set; }
    public int LineNumber { get; set; }
    public string RawJson { get; set; } = "{}";
    public string? NormalizedSku { get; set; }
    public int? ExpectedVersion { get; set; }
    public ImportRowStatus Status { get; set; }
    public string? Error { get; set; }
}

public sealed class ExceptionCase
{
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public Guid? ProductId { get; set; }
    public string? Owner { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public string? Action { get; set; }
    public string OwnerRole { get; set; } = "";
    public string ReasonCode { get; set; } = "";
    public string Evidence { get; set; } = "";
    public ExceptionStatus Status { get; set; } = ExceptionStatus.Open;
    public string? VerifiedOutcome { get; set; }
    public int Version { get; set; } = 1;
}

public sealed class ExportAttempt
{
    public int Version { get; set; } = 1;
    public string? WithdrawalRequestedBy { get; set; }
    public string? WithdrawalReason { get; set; }
    public DateTimeOffset? WithdrawalRequestedAt { get; set; }
    public int? WithdrawalMappingVersion { get; set; }
    public string? WithdrawalConfirmedBy { get; set; }
    public string? WithdrawalEvidence { get; set; }
    public DateTimeOffset? WithdrawalEffectiveAt { get; set; }

    public string? CsvContent { get; set; }
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public string ShopId { get; set; } = "";
    public Guid ProductId { get; set; }
    public Guid MappingId { get; set; }
    public int ProductVersion { get; set; }
    public ExportStatus Status { get; set; }
    public string Evidence { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AuditLog
{
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public Guid? ProductId { get; set; }
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class IdempotencyRecord
{
    public Guid Id { get; set; }
    public string Scope { get; set; } = "";
    public string Key { get; set; } = "";
    public string PayloadHash { get; set; } = "";
    public int StatusCode { get; set; }
    public string ResponseJson { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class OutboxMessage
{
    public Guid Id { get; set; }
    public string Type { get; set; } = "";
    public string PayloadJson { get; set; } = "{}";
    public string Scope { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public long NextAttemptUtcTicks { get; set; }
    public string? LastError { get; set; }
}

public sealed class SourceAuthority
{
    public SourceMode? PendingMode { get; set; }
    public string? RequestedBy { get; set; }
    public Guid Id { get; set; }
    public string LegalEntityId { get; set; } = "";
    public string ShopId { get; set; } = "";
    public SourceMode Mode { get; set; } = SourceMode.Standalone;
    public int Version { get; set; } = 1;
    public string? Checkpoint { get; set; }
}
