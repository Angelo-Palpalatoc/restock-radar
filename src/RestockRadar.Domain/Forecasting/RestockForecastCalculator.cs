namespace RestockRadar.Domain.Forecasting;

public enum RestockRiskLevel
{
    NoVelocity = 0,
    Healthy = 1,
    Warning = 2,
    Critical = 3,
    OutOfStock = 4
}

public sealed record SkuForecastInput(
    string SkuCode,
    int OnHandUnits,
    int InboundUnits,
    int LeadTimeDays,
    int SafetyStockDays,
    int TargetCoverDays = 30);

public sealed record DailySaleSample(
    DateOnly SaleDate,
    int UnitsSold);

public sealed record RestockForecastResult(
    string SkuCode,
    int WindowDays,
    int TotalWindowUnitsSold,
    decimal AverageDailySales,
    decimal? DaysOfCover,
    int ReorderPointUnits,
    int RecommendedOrderUnits,
    RestockRiskLevel RiskLevel);

public static class RestockForecastCalculator
{
    public static RestockForecastResult Evaluate(
        SkuForecastInput input,
        IReadOnlyList<DailySaleSample> sales,
        DateOnly asOfDate,
        int windowDays = 14)
    {
        throw new NotImplementedException();
    }
}
