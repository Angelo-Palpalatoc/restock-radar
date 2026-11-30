using RestockRadar.Domain.Listings;

namespace RestockRadar.Domain.Tests;

public sealed class ListingSnapshotDifferTests
{
    private static readonly DateTime T1 = new(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime T2 = new(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void DetectRegressions_FlagsRatingDrop_PriceShift_AndBuyBoxLoss()
    {
        var prev = new ListingSnapshotRecord("HV-MAT-2436", "Amazon US", T1, 24.99m, 4.6m, 1420, true);
        var curr = new ListingSnapshotRecord("HV-MAT-2436", "Amazon US", T2, 21.99m, 4.0m, 1468, false);

        var alerts = ListingSnapshotDiffer.DetectRegressions(prev, curr);

        Assert.Equal(3, alerts.Count);
        Assert.Contains(alerts, a => a.AlertType == ListingAlertType.RatingDrop && a.Severity == AlertSeverity.Critical);
        Assert.Contains(alerts, a => a.AlertType == ListingAlertType.PriceShift && a.Severity == AlertSeverity.Warning);
        Assert.Contains(alerts, a => a.AlertType == ListingAlertType.BuyBoxLost && a.Severity == AlertSeverity.Critical);
    }

    [Fact]
    public void DetectRegressions_IgnoresSmallFluctuationsWithinThresholds()
    {
        var prev = new ListingSnapshotRecord("HV-MAT-2436", "Amazon US", T1, 24.99m, 4.6m, 1420, true);
        var curr = new ListingSnapshotRecord("HV-MAT-2436", "Amazon US", T2, 23.99m, 4.5m, 1435, true);

        var alerts = ListingSnapshotDiffer.DetectRegressions(prev, curr);

        Assert.Empty(alerts);
    }

    [Fact]
    public void DetectRegressions_MarksModerateRatingDropAsWarning()
    {
        var prev = new ListingSnapshotRecord("HV-LINER-12", "Amazon US", T1, 16.00m, 4.5m, 500, true);
        var curr = new ListingSnapshotRecord("HV-LINER-12", "Amazon US", T2, 16.00m, 4.3m, 512, true);

        var alerts = ListingSnapshotDiffer.DetectRegressions(prev, curr);

        var alert = Assert.Single(alerts);
        Assert.Equal(ListingAlertType.RatingDrop, alert.AlertType);
        Assert.Equal(AlertSeverity.Warning, alert.Severity);
    }

    [Fact]
    public void DetectRegressions_Throws_WhenSkuOrChannelDiffers()
    {
        var prev = new ListingSnapshotRecord("HV-MAT-2436", "Amazon US", T1, 24.99m, 4.6m, 1420, true);
        var curr = new ListingSnapshotRecord("HV-OTHER", "Amazon US", T2, 24.99m, 4.6m, 1420, true);

        Assert.Throws<ArgumentException>(() => ListingSnapshotDiffer.DetectRegressions(prev, curr));
    }
}
