using HomeServices.Infrastructure.Services;
using Xunit;

namespace HomeServices.UnitTests;

public class PricingTests
{
    [Fact]
    public void CalculatePricing_ComputesCommissionAndTotal()
    {
        var (subTotal, tax, discount, total, commission, proEarning) = BookingService.CalculatePricing(
            new[] { (499m, 1) },
            taxPercent: 0m,
            commissionPercent: 15m,
            discountAmount: 0m);

        Assert.Equal(499m, subTotal);
        Assert.Equal(0m, tax);
        Assert.Equal(0m, discount);
        Assert.Equal(499m, total);
        Assert.Equal(74.85m, commission);
        Assert.Equal(424.15m, proEarning);
    }

    [Fact]
    public void CalculatePricing_AppliesDiscountAndTax()
    {
        var (subTotal, tax, discount, total, commission, proEarning) = BookingService.CalculatePricing(
            new[] { (1000m, 1), (500m, 2) },
            taxPercent: 18m,
            commissionPercent: 10m,
            discountAmount: 200m);

        Assert.Equal(2000m, subTotal);
        Assert.Equal(360m, tax);
        Assert.Equal(200m, discount);
        Assert.Equal(2160m, total);
        Assert.Equal(200m, commission);
        Assert.Equal(1800m, proEarning);
    }
}
