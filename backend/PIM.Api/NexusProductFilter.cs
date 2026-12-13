using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Nodes;
using PIM.Application;
using PIM.Infrastructure;

namespace PIM.Api;

public sealed class NexusProductFilter(PimDbContext db) : IAsyncActionFilter, IAsyncResultFilter
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static bool EnforceFieldFilter(System.Security.Claims.ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true && user.HasClaim(c => c.Type == "pim_permission");

    public async Task OnActionExecutionAsync(ActionExecutingContext c, ActionExecutionDelegate next)
    {
        if (!EnforceFieldFilter(c.HttpContext.User)) { await next(); return; }
        var p = c.HttpContext.User;
        foreach (var input in c.ActionArguments.Values.ToArray())
        {
            ProductInput? after = input is ProductInput create ? create : input is UpdateProductInput update ? update.Product : null;
            if (after is null) continue;
            JsonElement before = default;
            if (input is UpdateProductInput && c.ActionArguments.TryGetValue("id", out var id) && id is Guid key)
            {
                var existing = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == key);
                if (existing is not null)
                {
                    var snapshot = JsonSerializer.SerializeToNode(existing, Json)!;
                    snapshot["attributes"] = JsonNode.Parse(existing.AttributesJson);
                    before = JsonSerializer.SerializeToElement(snapshot, Json);
                    if (!p.HasClaim("pim_permission", "pim.products.cost.read") && input is UpdateProductInput updateInput)
                    {
                        // Masked fields arrive as null from the read DTO; preserve them, rather than erasing hidden financial data.
                        if (after.CostMinor is null && after.OtherCostsMinor is null && after.SellerFeeRate is null && after.MinimumMarginRate is null && after.VoucherFundingMinor is null)
                        {
                            after = after with { CostMinor = existing.CostMinor, OtherCostsMinor = existing.OtherCostsMinor, SellerFeeRate = existing.SellerFeeRate, MinimumMarginRate = existing.MinimumMarginRate, VoucherFundingMinor = existing.VoucherFundingMinor };
                            var argument = c.ActionArguments.First(x => ReferenceEquals(x.Value, input)).Key;
                            c.ActionArguments[argument] = updateInput with { Product = after };
                        }
                    }
                }
            }
            var values = JsonSerializer.SerializeToElement(after, Json);
            foreach (var field in values.EnumerateObject())
            {
                var changed = before.ValueKind == JsonValueKind.Object ? !before.TryGetProperty(field.Name, out var old) || old.ToString() != field.Value.ToString() : field.Value.ValueKind != JsonValueKind.Null;
                if (!changed) continue;
                var permission = field.Name is "costMinor" or "salePriceMinor" or "sellerFeeRate" or "voucherFundingMinor" or "minimumMarginRate" or "otherCostsMinor" ? "pim.products.price.write" :
                    field.Name is "netWeight" or "grossWeight" or "length" or "width" or "height" ? "pim.products.package.write" : "pim.products.write";
                if (!p.HasClaim("pim_permission", permission)) { c.Result = new ObjectResult(new { code = "FIELD_DENIED", message = "Không có quyền sửa trường " + field.Name }) { StatusCode = 403 }; return; }
            }
        }
        await next();
    }

    public async Task OnResultExecutionAsync(ResultExecutingContext c, ResultExecutionDelegate next)
    {
        if (EnforceFieldFilter(c.HttpContext.User) && !c.HttpContext.User.HasClaim("pim_permission", "pim.products.cost.read") && c.Result is ObjectResult result && result.Value is not null)
        {
            var options = new JsonSerializerOptions(Json); options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase)); options.Converters.Add(new MinorAmountStringConverter());
            var node = JsonSerializer.SerializeToNode(result.Value, options); Redact(node); result.Value = node; result.DeclaredType = typeof(JsonNode);
        }
        await next();
    }

    static void Redact(JsonNode? node)
    {
        if (node is JsonObject obj) foreach (var key in obj.Select(x => x.Key).ToArray())
            {
                if (new[] { "costMinor", "otherCostsMinor", "sellerFeeRate", "minimumMarginRate", "voucherFundingMinor", "snapshotJson", "legacyPriceRaw" }.Contains(key, StringComparer.OrdinalIgnoreCase)) obj[key] = null;
                else Redact(obj[key]);
            }
        else if (node is JsonArray array) foreach (var child in array) Redact(child);
    }
}
