using RestockRadar.Domain.Forecasting;

namespace RestockRadar.Domain.Tests;

public sealed class RestockForecastCalculatorTests
{
    private static readonly DateOnly AsOf = new(2026, 11, 30);

    [Fact]
    public void Evaluate_CountsMissingDaysAsZero_WhenCalculatingMovingAverage()
    {
        var input = new SkuForecastInput(
            SkuCode: "HV-MAT-2436",
            OnHandUnits: 200,
            InboundUnits: 0,
            LeadTimeDays: 10,
            SafetyStockDays: 5,
            TargetCoverDays: 30);

        // Only 2 days have sales inside a 14-day window: 70 units total => 5.0 units/day (NOT 35/day).
        var sales = new List<DailySaleSample>
        {
            new(AsOf.AddDays(-1), 40),
            new(AsOf.AddDays(-5), 30),
        };

        var result = RestockForecastCalculator.Evaluate(input, sales, AsOf, windowDays: 14);

        Assert.Equal(70, result.TotalWindowUnitsSold);
        Assert.Equal(5.00m, result.AverageDailySales);
        Assert.Equal(40.0m, result.DaysOfCover);
        Assert.Equal(75, result.ReorderPointUnits);
        Assert.Equal(25, result.RecommendedOrderUnits);
        Assert.Equal(RestockRiskLevel.Healthy, result.RiskLevel);
    }

    [Fact]
    public void Evaluate_ExcludesSalesOutsideTrailingWindowAndFutureDates()
    {
        var input = new SkuForecastInput("HV-LINER-12", 140, 0, 14, 7, 30);
        var sales = new List<DailySaleSample>
        {
            new(AsOf.AddDays(-14), 999), // 15th day back — outside 14-day inclusive window
            new(AsOf.AddDays(1), 999),   // future date — excluded
            new(AsOf.AddDays(-13), 70),  // earliest day in window
            new(AsOf, 70),               // latest day in window
        };

        var result = RestockForecastCalculator.Evaluate(input, sales, AsOf, windowDays: 14);

        Assert.Equal(140, result.TotalWindowUnitsSold);
        Assert.Equal(10.00m, result.AverageDailySales);
        Assert.Equal(14.0m, result.DaysOfCover);
        Assert.Equal(RestockRiskLevel.Critical, result.RiskLevel);
    }

    [Fact]
    public void Evaluate_ReturnsOutOfStock_WhenOnHandIsZero()
    {
        var input = new SkuForecastInput("HV-RUG-3048", 0, 100, 12, 6, 30);
        var sales = new List<DailySaleSample> { new(AsOf, 140) };

        var result = RestockForecastCalculator.Evaluate(input, sales, AsOf, windowDays: 14);

        Assert.Equal(RestockRiskLevel.OutOfStock, result.RiskLevel);
        Assert.Equal(0m, result.DaysOfCover);
        // Velocity = 10/day; ReorderPoint = 180; TargetCover = 300; Need 480 - 100 inbound = 380
        Assert.Equal(380, result.RecommendedOrderUnits);
    }

    [Fact]
    public void Evaluate_ReturnsWarning_WhenCoverBetweenLeadTimeAndReorderThreshold()
    {
        var input = new SkuForecastInput("HV-BOWL-LG", 160, 0, LeadTimeDays: 14, SafetyStockDays: 7, TargetCoverDays: 30);
        var sales = new List<DailySaleSample> { new(AsOf, 140) }; // 10/day => 16 days of cover

        var result = RestockForecastCalculator.Evaluate(input, sales, AsOf, windowDays: 14);

        Assert.Equal(16.0m, result.DaysOfCover);
        Assert.Equal(RestockRiskLevel.Warning, result.RiskLevel);
    }

    [Fact]
    public void Evaluate_ReturnsNoVelocity_WhenZeroSalesAndStockAvailable()
    {
        var input = new SkuForecastInput("HV-NEW-01", 250, 50, 14, 7, 30);

        var result = RestockForecastCalculator.Evaluate(input, [], AsOf, windowDays: 14);

        Assert.Equal(0m, result.AverageDailySales);
        Assert.Null(result.DaysOfCover);
        Assert.Equal(0, result.ReorderPointUnits);
        Assert.Equal(0, result.RecommendedOrderUnits);
        Assert.Equal(RestockRiskLevel.NoVelocity, result.RiskLevel);
    }

    [Fact]
    public void Evaluate_ClampsRecommendedOrderAtZero_WhenInboundCoversTarget()
    {
        var input = new SkuForecastInput("HV-PAD-8X10", 100, 600, 14, 7, 30);
        var sales = new List<DailySaleSample> { new(AsOf, 140) }; // 10/day => need 510 total, have 700

        var result = RestockForecastCalculator.Evaluate(input, sales, AsOf, windowDays: 14);

        Assert.Equal(0, result.RecommendedOrderUnits);
    }

    [Theory]
    [InlineData(-1, 0, 10, 5, 14)]
    [InlineData(10, -1, 10, 5, 14)]
    [InlineData(10, 0, -1, 5, 14)]
    [InlineData(10, 0, 10, -1, 14)]
    [InlineData(10, 0, 10, 5, 0)]
    [InlineData(10, 0, 10, 5, 91)]
    public void Evaluate_ThrowsArgumentOutOfRange_OnInvalidInputs(
        int onHand, int inbound, int leadTime, int safetyStock, int windowDays)
    {
        var input = new SkuForecastInput("HV-TEST", onHand, inbound, leadTime, safetyStock);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => RestockForecastCalculator.Evaluate(input, [], AsOf, windowDays));
    }
}
