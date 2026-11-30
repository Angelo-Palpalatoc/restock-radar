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
    public static IReadOnlyList<ListingRegressionAlert> DetectRegressions(
        ListingSnapshotRecord previous,
        ListingSnapshotRecord current)
    {
        throw new NotImplementedException();
    }
}
