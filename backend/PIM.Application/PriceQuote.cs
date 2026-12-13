using System.Globalization;
namespace PIM.Application;

// Money is stored in minor units. Quote inputs are explicit assumptions, not a live channel price.
public sealed record VoucherQuote(long AmountMinor, string Funding);
public sealed record PriceQuoteInput(long? SalePriceMinor, long? CostMinor, decimal? SellerFeeRate, IReadOnlyList<VoucherQuote> Vouchers, long? OtherCostsMinor, decimal? MinimumMarginRate, string? Currency = null);
public static class PriceQuote
{
    public static object Evaluate(PriceQuoteInput x)
    {
        if (string.IsNullOrWhiteSpace(x.Currency) || x.SalePriceMinor is null || x.CostMinor is null || x.SellerFeeRate is null || x.OtherCostsMinor is null || x.MinimumMarginRate is null)
            return new { status = "missingData", reason = "Cần giá bán, giá vốn, phí, chi phí khác và biên tối thiểu. Giá trị 0 phải được xác nhận." };
        if (x.SalePriceMinor <= 0 || x.CostMinor < 0 || x.OtherCostsMinor < 0 || x.SellerFeeRate is < 0 or > 1 || x.MinimumMarginRate is < 0 or > 1 || x.Vouchers.Any(v => v.AmountMinor < 0 || v.Funding is not ("seller" or "platform")))
            throw new ArgumentException("Giá, phí hoặc nguồn tài trợ voucher không hợp lệ.");
        decimal seller = x.Vouchers.Where(v => v.Funding == "seller").Sum(v => (decimal)v.AmountMinor);
        decimal platform = x.Vouchers.Where(v => v.Funding == "platform").Sum(v => (decimal)v.AmountMinor);
        decimal net = x.SalePriceMinor.Value - seller;
        if (net - platform < 0) throw new ArgumentException("Tổng voucher vượt giá bán.");
        decimal fee = decimal.Round(net * x.SellerFeeRate.Value, 0, MidpointRounding.AwayFromZero);
        decimal contribution = net - fee - x.CostMinor.Value - x.OtherCostsMinor.Value;
        decimal margin = net > 0 ? contribution / net : -1;
        return new { status = margin >= x.MinimumMarginRate ? "passed" : "blocked", netRevenueMinor = (net).ToString("0", CultureInfo.InvariantCulture), customerPaysMinor = (net - platform).ToString("0", CultureInfo.InvariantCulture), platformFundingMinor = (platform).ToString("0", CultureInfo.InvariantCulture), sellerVoucherMinor = (seller).ToString("0", CultureInfo.InvariantCulture), feeMinor = (fee).ToString("0", CultureInfo.InvariantCulture), contributionMinor = (contribution).ToString("0", CultureInfo.InvariantCulture), marginRate = margin, minimumMarginRate = x.MinimumMarginRate, assumption = "Phí trên doanh thu sau voucher người bán; voucher sàn là khoản tài trợ đã xác nhận, không cộng doanh thu lần hai." };
    }
}
