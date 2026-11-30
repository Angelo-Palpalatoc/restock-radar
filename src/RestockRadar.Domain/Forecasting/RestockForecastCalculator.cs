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
    public const int MinWindowDays = 1;
    public const int MaxWindowDays = 90;

    public static RestockForecastResult Evaluate(
        SkuForecastInput input,
        IReadOnlyList<DailySaleSample> sales,
        DateOnly asOfDate,
        int windowDays = 14)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(sales);

        if (string.IsNullOrWhiteSpace(input.SkuCode))
            throw new ArgumentException("SKU code is required.", nameof(input));
        if (input.OnHandUnits < 0)
            throw new ArgumentOutOfRangeException(nameof(input), input.OnHandUnits, "On-hand units cannot be negative.");
        if (input.InboundUnits < 0)
            throw new ArgumentOutOfRangeException(nameof(input), input.InboundUnits, "Inbound units cannot be negative.");
        if (input.LeadTimeDays < 0)
            throw new ArgumentOutOfRangeException(nameof(input), input.LeadTimeDays, "Lead time days cannot be negative.");
        if (input.SafetyStockDays < 0)
            throw new ArgumentOutOfRangeException(nameof(input), input.SafetyStockDays, "Safety stock days cannot be negative.");
        if (input.TargetCoverDays < 0)
            throw new ArgumentOutOfRangeException(nameof(input), input.TargetCoverDays, "Target cover days cannot be negative.");
        if (windowDays < MinWindowDays || windowDays > MaxWindowDays)
            throw new ArgumentOutOfRangeException(nameof(windowDays), windowDays, $"Window days must be between {MinWindowDays} and {MaxWindowDays}.");

        var windowStart = asOfDate.AddDays(-(windowDays - 1));
        var totalWindowUnits = 0;

        foreach (var sale in sales)
        {
            if (sale.UnitsSold < 0)
                throw new ArgumentOutOfRangeException(nameof(sales), sale.UnitsSold, "Daily units sold cannot be negative.");

            if (sale.SaleDate >= windowStart && sale.SaleDate <= asOfDate)
            {
                totalWindowUnits += sale.UnitsSold;
            }
        }

        // Count missing days as 0 sales so sporadic SKUs do not have inflated velocity.
        var rawAverageDailySales = (decimal)totalWindowUnits / windowDays;
        var averageDailySales = Math.Round(rawAverageDailySales, 2, MidpointRounding.AwayFromZero);

        if (totalWindowUnits == 0)
        {
            var zeroVelocityRisk = input.OnHandUnits == 0
                ? RestockRiskLevel.OutOfStock
                : RestockRiskLevel.NoVelocity;

            return new RestockForecastResult(
                SkuCode: input.SkuCode,
                WindowDays: windowDays,
                TotalWindowUnitsSold: 0,
                AverageDailySales: 0m,
                DaysOfCover: input.OnHandUnits == 0 ? 0m : null,
                ReorderPointUnits: 0,
                RecommendedOrderUnits: 0,
                RiskLevel: zeroVelocityRisk);
        }

        var rawDaysOfCover = input.OnHandUnits / rawAverageDailySales;
        var daysOfCover = Math.Round(rawDaysOfCover, 1, MidpointRounding.AwayFromZero);

        var reorderPoint = (int)Math.Ceiling(rawAverageDailySales * (input.LeadTimeDays + input.SafetyStockDays));
        var targetCoverUnits = (int)Math.Ceiling(rawAverageDailySales * input.TargetCoverDays);
        var netNeeded = reorderPoint + targetCoverUnits - (input.OnHandUnits + input.InboundUnits);
        var recommendedOrder = Math.Max(0, netNeeded);

        var riskLevel = ClassifyRisk(input.OnHandUnits, rawDaysOfCover, input.LeadTimeDays, input.SafetyStockDays);

        return new RestockForecastResult(
            SkuCode: input.SkuCode,
            WindowDays: windowDays,
            TotalWindowUnitsSold: totalWindowUnits,
            AverageDailySales: averageDailySales,
            DaysOfCover: daysOfCover,
            ReorderPointUnits: reorderPoint,
            RecommendedOrderUnits: recommendedOrder,
            RiskLevel: riskLevel);
    }

    private static RestockRiskLevel ClassifyRisk(int onHandUnits, decimal daysOfCover, int leadTimeDays, int safetyStockDays)
    {
        if (onHandUnits == 0)
            return RestockRiskLevel.OutOfStock;
        if (daysOfCover <= leadTimeDays)
            return RestockRiskLevel.Critical;
        if (daysOfCover <= leadTimeDays + safetyStockDays)
            return RestockRiskLevel.Warning;

        return RestockRiskLevel.Healthy;
    }
}
