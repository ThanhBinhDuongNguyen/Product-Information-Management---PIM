using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PIM.Domain;

namespace PIM.Infrastructure;
public sealed record AttributeRule(string Code, string Label, string Type, bool Required, string? Unit, string[]? Options);
public static class CatalogSchema
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    public static Dictionary<string,string> ReadAttributes(string? json) => string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<Dictionary<string,string>>(json, Json) ?? [];
    public static async Task ValidateAsync(PimDbContext db, Product p, bool required, CancellationToken ct)
    {
        var family = await db.CatalogFamilies.AsNoTracking().SingleOrDefaultAsync(x => x.LegalEntityId == p.LegalEntityId && x.Code == p.Family, ct);
        if (family is null) { if(required)throw new HoldException("FAMILY_SCHEMA_REQUIRED",["Họ sản phẩm chưa có bộ quy tắc được khai báo. Tạo schema trong Danh mục / thuộc tính trước khi phát hành."]);return; }
        var values = ReadAttributes(p.AttributesJson);
        foreach (var rule in JsonSerializer.Deserialize<AttributeRule[]>(family.RulesJson, Json) ?? [])
        {
            var value = values.GetValueOrDefault(rule.Code);
            if (string.IsNullOrWhiteSpace(value)) { if (required && rule.Required) throw new ArgumentException($"Thiếu thuộc tính: {rule.Label}"); continue; }
            if (rule.Type == "number" && !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _)) throw new ArgumentException($"Thuộc tính {rule.Label} cần giá trị số ({rule.Unit}).");
            if (rule.Type == "enum" && !(rule.Options ?? []).Contains(value)) throw new ArgumentException($"Giá trị {rule.Label} không thuộc danh sách cho phép.");
        }
    }
}
