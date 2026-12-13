using PIM.Domain;

namespace PIM.Application;

public sealed record ProductInput(string LegalEntityId, string Sku, string Name, string Family, string Uom, string BrandCode, string? Gtin, decimal? NetWeight, decimal? GrossWeight, decimal? Length, decimal? Width, decimal? Height, string? CountryOfOrigin, int? WarrantyMonths, string? ReturnPolicy, string? ContactEmail, string? Currency, long? CostMinor, long? SalePriceMinor, decimal? SellerFeeRate, long? VoucherFundingMinor, Dictionary<string,string>? Attributes = null, decimal? MinimumMarginRate = null, long? OtherCostsMinor = null,string? PackagingSourceReference=null,DateTimeOffset? PackagingMeasuredAt=null);
public sealed record UpdateProductInput(ProductInput Product, int ExpectedVersion, string Reason);
public sealed record CreateMappingInput(string LegalEntityId, Guid ProductId, string Channel, string ShopId, string ListingId, string VariantId, DateTimeOffset EffectiveAt, string Uom);
public sealed record SupersedeMappingInput(Guid MappingId, DateTimeOffset EffectiveAt, int ExpectedVersion);
public sealed record ImportLineInput(int LineNumber, string Sku, string? Name, string? Family, int? ExpectedVersion, string RawJson);
public sealed record ImportPreviewInput(string LegalEntityId, string ShopId, string FileName, IReadOnlyList<ImportLineInput> Lines);
public sealed record ExportInput(string LegalEntityId, string ShopId, Guid ProductId, Guid MappingId, int ExpectedProductVersion);
public sealed record ExceptionTransitionInput(ExceptionStatus Status, int ExpectedVersion, string Evidence, string? VerifiedOutcome, string? Owner = null, DateTimeOffset? DueAt = null, string? Action = null, string? OwnerRole = null);
public sealed record SourceSwitchInput(string LegalEntityId, string ShopId, SourceMode TargetMode, int ExpectedVersion, string Checkpoint);
public sealed record ProductDto(Guid Id, string LegalEntityId, string Sku, string Name, string Family, string Uom, string BrandCode, ProductStatus Status, int Version, string? Gtin, decimal? NetWeight, decimal? GrossWeight, decimal? Length, decimal? Width, decimal? Height, string? CountryOfOrigin, int? WarrantyMonths, string? ReturnPolicy, string? ContactEmail, string? Currency, long? CostMinor, long? SalePriceMinor, decimal? SellerFeeRate, long? VoucherFundingMinor, Dictionary<string,string>? Attributes = null, decimal? MinimumMarginRate = null, long? OtherCostsMinor = null);
public sealed record ApiHold(string Code, IReadOnlyList<string> Reasons);
