using Microsoft.EntityFrameworkCore;
using RestockRadar.Domain.Forecasting;
using RestockRadar.Domain.Listings;
using RestockRadar.Domain.Reviews;
using RestockRadar.Infrastructure.Persistence.Mongo;
using RestockRadar.Infrastructure.Persistence.Postgres;

namespace RestockRadar.Infrastructure.Services;

public sealed record SkuOverviewDto(
    string SkuCode,
    string Name,
    string Category,
    string PrimaryChannel,
    decimal UnitCostUsd,
    int OnHandUnits,
    int InboundUnits,
    int LeadTimeDays,
    int SafetyStockDays,
    int TargetCoverDays,
    decimal AverageDailySales,
    decimal? DaysOfCover,
    int ReorderPointUnits,
    int RecommendedOrderUnits,
    RestockRiskLevel RiskLevel,
    decimal? LatestPriceUsd,
    decimal? LatestRating,
    bool? BuyBoxOwned,
    int ActiveAlertsCount,
    int NegativeReviewsCount);

public sealed record DashboardSummaryDto(
    int WindowDays,
    int TotalSkus,
    int SkusAtRisk,
    int OutOfStockCount,
    int CriticalCount,
    int WarningCount,
    int TotalRecommendedOrderUnits,
    decimal EstimatedRestockCostUsd,
    int ActiveListingAlertsCount,
    IReadOnlyList<SkuOverviewDto> Skus,
    IReadOnlyList<ListingRegressionAlert> ActiveAlerts,
    ReviewThemeSummary ReviewSummary);

public sealed record DailySalePointDto(DateOnly SaleDate, int UnitsSold, decimal RevenueUsd);

public sealed record InventoryAdjustmentDto(
    long Id,
    int DeltaUnits,
    int PreviousOnHand,
    int NewOnHand,
    string Reason,
    DateTime CreatedAtUtc);

public sealed record ListingSnapshotDto(
    string SkuCode,
    string Channel,
    DateTime CapturedAtUtc,
    decimal PriceUsd,
    decimal Rating,
    int ReviewCount,
    bool BuyBoxOwned,
    int? BsrRank,
    IReadOnlyDictionary<string, string> Attributes);

public sealed record SkuDetailDto(
    SkuOverviewDto Overview,
    IReadOnlyList<DailySalePointDto> DailySales,
    IReadOnlyList<InventoryAdjustmentDto> Adjustments,
    IReadOnlyList<ListingSnapshotDto> Snapshots,
    IReadOnlyList<ListingRegressionAlert> ActiveAlerts,
    ReviewThemeSummary ReviewSummary,
    IReadOnlyList<ReviewRecord> RecentReviews);

public sealed record CreateSnapshotInput(
    string Channel,
    decimal PriceUsd,
    decimal Rating,
    int ReviewCount,
    bool BuyBoxOwned,
    int? BsrRank,
    IReadOnlyDictionary<string, string>? Attributes);

public sealed record IngestSnapshotResultDto(
    ListingSnapshotDto Snapshot,
    IReadOnlyList<ListingRegressionAlert> DetectedAlerts);

public sealed class InventoryAdjustmentException(string message) : Exception(message);

public interface IOperationsService
{
    Task<DashboardSummaryDto> GetDashboardAsync(int windowDays, CancellationToken cancellationToken = default);
    Task<SkuDetailDto?> GetSkuDetailAsync(string skuCode, int windowDays, CancellationToken cancellationToken = default);
    Task<SkuOverviewDto?> AdjustInventoryAsync(string skuCode, int deltaUnits, string reason, int windowDays, CancellationToken cancellationToken = default);
    Task<IngestSnapshotResultDto?> IngestSnapshotAsync(string skuCode, CreateSnapshotInput input, CancellationToken cancellationToken = default);
}

public sealed class OperationsService(
    RestockRadarDbContext dbContext,
    IMarketplaceSnapshotStore mongoStore,
    IReviewThemeAnalyzer reviewThemeAnalyzer) : IOperationsService
{
    public async Task<DashboardSummaryDto> GetDashboardAsync(int windowDays, CancellationToken cancellationToken = default)
    {
        var clampedWindow = ClampWindow(windowDays);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var windowStart = today.AddDays(-(clampedWindow - 1));

        // Batched Postgres queries (zero N+1)
        var skus = await dbContext.Skus
            .AsNoTracking()
            .OrderBy(s => s.SkuCode)
            .ToListAsync(cancellationToken);

        var salesInWindow = await dbContext.DailySales
            .AsNoTracking()
            .Where(s => s.SaleDate >= windowStart && s.SaleDate <= today)
            .Select(s => new { s.SkuId, s.SaleDate, s.UnitsSold })
            .ToListAsync(cancellationToken);

        var salesBySku = salesInWindow
            .GroupBy(s => s.SkuId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<DailySaleSample>)g.Select(x => new DailySaleSample(x.SaleDate, x.UnitsSold)).ToList());

        // Batched MongoDB reads
        var allSnapshots = await mongoStore.GetAllSnapshotsAsync(cancellationToken);
        var allReviews = await mongoStore.GetAllReviewsAsync(cancellationToken);

        var snapshotsBySku = allSnapshots
            .GroupBy(s => s.SkuCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CapturedAtUtc).ToList(), StringComparer.OrdinalIgnoreCase);

        var reviewRecords = allReviews.Select(MapReview).ToList();
        var reviewsBySku = reviewRecords
            .GroupBy(r => r.SkuCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var skuRows = new List<SkuOverviewDto>(skus.Count);
        var allAlerts = new List<ListingRegressionAlert>();

        foreach (var sku in skus)
        {
            var skuSales = salesBySku.GetValueOrDefault(sku.Id, []);
            var forecast = EvaluateForecast(sku, skuSales, today, clampedWindow);

            snapshotsBySku.TryGetValue(sku.SkuCode, out var skuSnapshots);
            var latestSnapshot = SelectPrimarySnapshot(skuSnapshots, sku.PrimaryChannel);
            var skuAlerts = DetectLatestChannelAlerts(skuSnapshots);
            allAlerts.AddRange(skuAlerts);

            reviewsBySku.TryGetValue(sku.SkuCode, out var skuReviews);
            var negativeCount = skuReviews?.Count(r => r.Rating <= 3) ?? 0;

            skuRows.Add(MapOverview(sku, forecast, latestSnapshot, skuAlerts.Count, negativeCount));
        }

        var orderedSkus = skuRows
            .OrderByDescending(s => s.RiskLevel)
            .ThenBy(s => s.DaysOfCover ?? decimal.MaxValue)
            .ThenBy(s => s.SkuCode, StringComparer.Ordinal)
            .ToList();

        var orderedAlerts = allAlerts
            .OrderByDescending(a => a.Severity)
            .ThenByDescending(a => a.DetectedAtUtc)
            .ToList();

        var reviewSummary = reviewThemeAnalyzer.Analyze(reviewRecords);

        var outOfStockCount = orderedSkus.Count(s => s.RiskLevel == RestockRiskLevel.OutOfStock);
        var criticalCount = orderedSkus.Count(s => s.RiskLevel == RestockRiskLevel.Critical);
        var warningCount = orderedSkus.Count(s => s.RiskLevel == RestockRiskLevel.Warning);

        return new DashboardSummaryDto(
            WindowDays: clampedWindow,
            TotalSkus: orderedSkus.Count,
            SkusAtRisk: outOfStockCount + criticalCount + warningCount,
            OutOfStockCount: outOfStockCount,
            CriticalCount: criticalCount,
            WarningCount: warningCount,
            TotalRecommendedOrderUnits: orderedSkus.Sum(s => s.RecommendedOrderUnits),
            EstimatedRestockCostUsd: Math.Round(orderedSkus.Sum(s => s.RecommendedOrderUnits * s.UnitCostUsd), 2, MidpointRounding.AwayFromZero),
            ActiveListingAlertsCount: orderedAlerts.Count,
            Skus: orderedSkus,
            ActiveAlerts: orderedAlerts,
            ReviewSummary: reviewSummary);
    }

    public async Task<SkuDetailDto?> GetSkuDetailAsync(string skuCode, int windowDays, CancellationToken cancellationToken = default)
    {
        var normalizedCode = skuCode.Trim().ToUpperInvariant();
        var clampedWindow = ClampWindow(windowDays);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var chartStart = today.AddDays(-Math.Max(clampedWindow, 28) + 1);

        var sku = await dbContext.Skus
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SkuCode == normalizedCode, cancellationToken);

        if (sku is null) return null;

        var recordedSales = await dbContext.DailySales
            .AsNoTracking()
            .Where(s => s.SkuId == sku.Id && s.SaleDate >= chartStart && s.SaleDate <= today)
            .OrderBy(s => s.SaleDate)
            .Select(s => new DailySalePointDto(s.SaleDate, s.UnitsSold, s.RevenueUsd))
            .ToListAsync(cancellationToken);

        // Zero-fill missing dates so sparklines and chart averages match the zero-day velocity invariant.
        var salesByDate = recordedSales.ToDictionary(d => d.SaleDate);
        var totalChartDays = today.DayNumber - chartStart.DayNumber + 1;
        var dailySales = new List<DailySalePointDto>(totalChartDays);
        for (var i = 0; i < totalChartDays; i++)
        {
            var date = chartStart.AddDays(i);
            dailySales.Add(salesByDate.TryGetValue(date, out var existing)
                ? existing
                : new DailySalePointDto(date, 0, 0m));
        }

        var adjustments = await dbContext.InventoryAdjustments
            .AsNoTracking()
            .Where(a => a.SkuId == sku.Id)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(15)
            .Select(a => new InventoryAdjustmentDto(a.Id, a.DeltaUnits, a.PreviousOnHand, a.NewOnHand, a.Reason, a.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        var snapshots = await mongoStore.GetSnapshotsForSkuAsync(sku.SkuCode, limit: 50, cancellationToken);
        var reviewDocs = await mongoStore.GetReviewsForSkuAsync(sku.SkuCode, cancellationToken);
        var reviewRecords = reviewDocs.Select(MapReview).ToList();

        var forecast = EvaluateForecast(
            sku,
            dailySales.Select(d => new DailySaleSample(d.SaleDate, d.UnitsSold)).ToList(),
            today,
            clampedWindow);

        var alerts = DetectLatestChannelAlerts(snapshots);
        var reviewSummary = reviewThemeAnalyzer.Analyze(reviewRecords);
        var overview = MapOverview(sku, forecast, SelectPrimarySnapshot(snapshots, sku.PrimaryChannel), alerts.Count, reviewSummary.NegativeReviewsCount);

        return new SkuDetailDto(
            Overview: overview,
            DailySales: dailySales,
            Adjustments: adjustments,
            Snapshots: snapshots.Select(MapSnapshotDto).ToList(),
            ActiveAlerts: alerts,
            ReviewSummary: reviewSummary,
            RecentReviews: reviewRecords.Take(12).ToList());
    }

    public async Task<SkuOverviewDto?> AdjustInventoryAsync(
        string skuCode,
        int deltaUnits,
        string reason,
        int windowDays,
        CancellationToken cancellationToken = default)
    {
        if (deltaUnits == 0)
            throw new ArgumentOutOfRangeException(nameof(deltaUnits), "Delta units must be non-zero.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Adjustment reason is required.", nameof(reason));

        var normalizedCode = skuCode.Trim().ToUpperInvariant();
        var trimmedReason = reason.Trim();

        // Serialize concurrent adjustments on the same SKU row via SELECT ... FOR UPDATE to prevent lost updates.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var sku = await dbContext.Skus
            .FromSqlInterpolated($"SELECT * FROM skus WHERE sku_code = {normalizedCode} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);

        if (sku is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var previousOnHand = sku.OnHandUnits;
        int nextOnHand;
        try
        {
            nextOnHand = checked(previousOnHand + deltaUnits);
        }
        catch (OverflowException)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new InventoryAdjustmentException("Inventory adjustment exceeds supported integer bounds.");
        }

        if (nextOnHand < 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new InventoryAdjustmentException($"Adjustment of {deltaUnits} would result in negative inventory (current on-hand: {previousOnHand}).");
        }

        var now = DateTime.UtcNow;
        sku.OnHandUnits = nextOnHand;
        sku.UpdatedAtUtc = now;

        dbContext.InventoryAdjustments.Add(new InventoryAdjustmentEntity
        {
            SkuId = sku.Id,
            DeltaUnits = deltaUnits,
            PreviousOnHand = previousOnHand,
            NewOnHand = nextOnHand,
            Reason = trimmedReason,
            CreatedAtUtc = now
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var detail = await GetSkuDetailAsync(sku.SkuCode, windowDays, cancellationToken);
        return detail?.Overview;
    }

    public async Task<IngestSnapshotResultDto?> IngestSnapshotAsync(
        string skuCode,
        CreateSnapshotInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var normalizedCode = skuCode.Trim().ToUpperInvariant();
        var normalizedChannel = input.Channel.Trim();
        var exists = await dbContext.Skus.AnyAsync(s => s.SkuCode == normalizedCode, cancellationToken);
        if (!exists) return null;

        var previousForChannel = await mongoStore.GetLatestSnapshotForChannelAsync(normalizedCode, normalizedChannel, cancellationToken);

        var doc = new ListingSnapshotDocument
        {
            SkuCode = normalizedCode,
            Channel = normalizedChannel,
            CapturedAtUtc = DateTime.UtcNow,
            PriceUsd = input.PriceUsd,
            Rating = input.Rating,
            ReviewCount = input.ReviewCount,
            BuyBoxOwned = input.BuyBoxOwned,
            BsrRank = input.BsrRank
        };

        if (input.Attributes is not null)
        {
            foreach (var kvp in input.Attributes)
            {
                doc.Attributes[kvp.Key] = kvp.Value;
            }
        }

        await mongoStore.InsertSnapshotAsync(doc, cancellationToken);

        IReadOnlyList<ListingRegressionAlert> alerts = previousForChannel is null
            ? []
            : ListingSnapshotDiffer.DetectRegressions(MapSnapshotRecord(previousForChannel), MapSnapshotRecord(doc));

        return new IngestSnapshotResultDto(MapSnapshotDto(doc), alerts);
    }

    private static int ClampWindow(int windowDays) =>
        Math.Clamp(windowDays, RestockForecastCalculator.MinWindowDays, RestockForecastCalculator.MaxWindowDays);

    private static RestockForecastResult EvaluateForecast(
        SkuEntity sku,
        IReadOnlyList<DailySaleSample> sales,
        DateOnly asOfDate,
        int windowDays)
    {
        var input = new SkuForecastInput(
            sku.SkuCode,
            sku.OnHandUnits,
            sku.InboundUnits,
            sku.LeadTimeDays,
            sku.SafetyStockDays,
            sku.TargetCoverDays);

        return RestockForecastCalculator.Evaluate(input, sales, asOfDate, windowDays);
    }

    private static ListingSnapshotDocument? SelectPrimarySnapshot(
        IReadOnlyList<ListingSnapshotDocument>? snapshots,
        string primaryChannel)
    {
        if (snapshots is null || snapshots.Count == 0) return null;

        foreach (var snapshot in snapshots)
        {
            if (string.Equals(snapshot.Channel, primaryChannel, StringComparison.OrdinalIgnoreCase))
            {
                return snapshot;
            }
        }

        return snapshots[0];
    }

    private static List<ListingRegressionAlert> DetectLatestChannelAlerts(IReadOnlyList<ListingSnapshotDocument>? snapshots)
    {
        if (snapshots is null || snapshots.Count < 2) return [];

        var alerts = new List<ListingRegressionAlert>();
        foreach (var channelGroup in snapshots.GroupBy(s => s.Channel, StringComparer.OrdinalIgnoreCase))
        {
            var latestTwo = channelGroup.OrderByDescending(s => s.CapturedAtUtc).Take(2).ToList();
            if (latestTwo.Count == 2)
            {
                alerts.AddRange(ListingSnapshotDiffer.DetectRegressions(
                    MapSnapshotRecord(latestTwo[1]),
                    MapSnapshotRecord(latestTwo[0])));
            }
        }

        return alerts;
    }

    private static SkuOverviewDto MapOverview(
        SkuEntity sku,
        RestockForecastResult forecast,
        ListingSnapshotDocument? latestSnapshot,
        int activeAlertsCount,
        int negativeReviewsCount) =>
        new(
            SkuCode: sku.SkuCode,
            Name: sku.Name,
            Category: sku.Category,
            PrimaryChannel: sku.PrimaryChannel,
            UnitCostUsd: sku.UnitCostUsd,
            OnHandUnits: sku.OnHandUnits,
            InboundUnits: sku.InboundUnits,
            LeadTimeDays: sku.LeadTimeDays,
            SafetyStockDays: sku.SafetyStockDays,
            TargetCoverDays: sku.TargetCoverDays,
            AverageDailySales: forecast.AverageDailySales,
            DaysOfCover: forecast.DaysOfCover,
            ReorderPointUnits: forecast.ReorderPointUnits,
            RecommendedOrderUnits: forecast.RecommendedOrderUnits,
            RiskLevel: forecast.RiskLevel,
            LatestPriceUsd: latestSnapshot?.PriceUsd,
            LatestRating: latestSnapshot?.Rating,
            BuyBoxOwned: latestSnapshot?.BuyBoxOwned,
            ActiveAlertsCount: activeAlertsCount,
            NegativeReviewsCount: negativeReviewsCount);

    private static ListingSnapshotRecord MapSnapshotRecord(ListingSnapshotDocument doc) =>
        new(doc.SkuCode, doc.Channel, doc.CapturedAtUtc, doc.PriceUsd, doc.Rating, doc.ReviewCount, doc.BuyBoxOwned);

    private static ListingSnapshotDto MapSnapshotDto(ListingSnapshotDocument doc) =>
        new(doc.SkuCode, doc.Channel, doc.CapturedAtUtc, doc.PriceUsd, doc.Rating, doc.ReviewCount, doc.BuyBoxOwned, doc.BsrRank, doc.Attributes);

    private static ReviewRecord MapReview(ProductReviewDocument doc) =>
        new(doc.SkuCode, doc.Channel, doc.Rating, doc.Title, doc.Body, doc.ReviewedAtUtc);
}
