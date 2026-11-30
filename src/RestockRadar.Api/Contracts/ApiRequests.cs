using System.ComponentModel.DataAnnotations;

namespace RestockRadar.Api.Contracts;

public sealed record AdjustInventoryRequest(
    [property: Range(-100000, 100000)] int DeltaUnits,
    [property: Required, StringLength(200, MinimumLength = 3)] string Reason,
    [property: Range(1, 90)] int WindowDays = 14);

public sealed record CreateListingSnapshotRequest(
    [property: Required, StringLength(40, MinimumLength = 2)] string Channel,
    [property: Range(0.01, 100000)] decimal PriceUsd,
    [property: Range(1.0, 5.0)] decimal Rating,
    [property: Range(0, 10000000)] int ReviewCount,
    bool BuyBoxOwned,
    [property: Range(1, 100000000)] int? BsrRank,
    Dictionary<string, string>? Attributes);
