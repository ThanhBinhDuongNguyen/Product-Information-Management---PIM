using System.Globalization;
using System.Text;
using System.Text.Json;
using PIM.Domain;

namespace PIM.Application;
public static class ExportCsv
{
    public static string Build(ProductDto p, ChannelMapping mapping, int productVersion, IEnumerable<MediaAsset> assets,IEnumerable<PackagingMeasurement>? packaging=null,int? familySchemaVersion=null,string? familyRulesJson=null)
    {
        string Cell(object? value) {
            var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            if (text.Length > 0 && "=+-@\t\r".Contains(text[0])) text = "'" + text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }
        var media = JsonSerializer.Serialize(assets.Select(a => new { a.Id, a.Code, a.Checksum, a.IsMain, a.MimeType, a.SizeBytes }));
        var headers = "sku,name,currency,salePriceMinor,shop,channel,listingId,variantId,productVersion,mappingVersion,gtin,uom,family,brand,countryOfOrigin,returnPolicy,contactEmail,warrantyMonths,netWeightKg,grossWeightKg,lengthCm,widthCm,heightCm,attributesJson,mediaJson,packagingJson,familySchemaVersion,familyRulesJson";
        object?[] values = [p.Sku,p.Name,p.Currency,p.SalePriceMinor,mapping.ShopId,mapping.Channel,mapping.ListingId,mapping.VariantId,productVersion,mapping.MappingVersion,p.Gtin,p.Uom,p.Family,p.BrandCode,p.CountryOfOrigin,p.ReturnPolicy,p.ContactEmail,p.WarrantyMonths,p.NetWeight,p.GrossWeight,p.Length,p.Width,p.Height,JsonSerializer.Serialize(p.Attributes),media,JsonSerializer.Serialize(packaging??[]),familySchemaVersion,familyRulesJson];
        return "\uFEFF" + headers + "\r\n" + string.Join(",", values.Select(Cell));
    }
}
