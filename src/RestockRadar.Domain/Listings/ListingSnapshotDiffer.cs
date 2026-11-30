using System.Globalization;

namespace RestockRadar.Domain.Listings;

public enum ListingAlertType
{
    RatingDrop = 0,
    PriceShift = 1,
    BuyBoxLost = 2
}

public enum AlertSeverity
{
    Warning = 0,
    Critical = 1
}

public sealed record ListingSnapshotRecord(
    string SkuCode,
    string Channel,
    DateTime CapturedAtUtc,
    decimal PriceUsd,
    decimal Rating,
    int ReviewCount,
    bool BuyBoxOwned);

public sealed record ListingRegressionAlert(
    string SkuCode,
    string Channel,
    ListingAlertType AlertType,
    AlertSeverity Severity,
    string Message,
    DateTime DetectedAtUtc);

public static class ListingSnapshotDiffer
{
    public const decimal RatingDropWarningThreshold = 0.2m;
    public const decimal RatingDropCriticalThreshold = 0.5m;
    public const decimal PriceShiftThresholdRatio = 0.10m;

    public static IReadOnlyList<ListingRegressionAlert> DetectRegressions(
        ListingSnapshotRecord previous,
        ListingSnapshotRecord current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);

        if (!string.Equals(previous.SkuCode, current.SkuCode, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(previous.Channel, current.Channel, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Snapshots must belong to the same SKU and channel.");
        }

        var alerts = new List<ListingRegressionAlert>(3);

        var ratingDrop = previous.Rating - current.Rating;
        if (ratingDrop >= RatingDropWarningThreshold)
        {
            var severity = ratingDrop >= RatingDropCriticalThreshold
                ? AlertSeverity.Critical
                : AlertSeverity.Warning;

            alerts.Add(new ListingRegressionAlert(
                SkuCode: current.SkuCode,
                Channel: current.Channel,
                AlertType: ListingAlertType.RatingDrop,
                Severity: severity,
                Message: string.Create(
                    CultureInfo.InvariantCulture,
                    $"Rating fell from {previous.Rating:0.0} to {current.Rating:0.0} (-{ratingDrop:0.0} stars)."),
                DetectedAtUtc: current.CapturedAtUtc));
        }

        if (previous.PriceUsd > 0m)
        {
            var priceDelta = current.PriceUsd - previous.PriceUsd;
            var priceRatio = Math.Abs(priceDelta) / previous.PriceUsd;

            if (priceRatio >= PriceShiftThresholdRatio)
            {
                var pct = Math.Round(priceRatio * 100m, 1, MidpointRounding.AwayFromZero);
                var direction = priceDelta < 0m ? "dropped" : "increased";
                alerts.Add(new ListingRegressionAlert(
                    SkuCode: current.SkuCode,
                    Channel: current.Channel,
                    AlertType: ListingAlertType.PriceShift,
                    Severity: AlertSeverity.Warning,
                    Message: string.Create(
                        CultureInfo.InvariantCulture,
                        $"Listing price {direction} {pct:0.0}% (${previous.PriceUsd:0.00} -> ${current.PriceUsd:0.00})."),
                    DetectedAtUtc: current.CapturedAtUtc));
            }
        }

        if (previous.BuyBoxOwned && !current.BuyBoxOwned)
        {
            alerts.Add(new ListingRegressionAlert(
                SkuCode: current.SkuCode,
                Channel: current.Channel,
                AlertType: ListingAlertType.BuyBoxLost,
                Severity: AlertSeverity.Critical,
                Message: $"Lost Buy Box ownership on {current.Channel}.",
                DetectedAtUtc: current.CapturedAtUtc));
        }

        return alerts;
    }
}
