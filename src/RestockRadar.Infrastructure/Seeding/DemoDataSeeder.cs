using Microsoft.EntityFrameworkCore;
using RestockRadar.Infrastructure.Persistence.Mongo;
using RestockRadar.Infrastructure.Persistence.Postgres;

namespace RestockRadar.Infrastructure.Seeding;

public sealed class DemoDataSeeder(
    RestockRadarDbContext dbContext,
    IMarketplaceSnapshotStore mongoStore)
{
    public async Task SeedIfEmptyAsync(CancellationToken cancellationToken = default)
    {
        await mongoStore.EnsureIndexesAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        if (!await dbContext.Skus.AnyAsync(cancellationToken))
        {
            var skus = BuildSyntheticCatalog(now);
            dbContext.Skus.AddRange(skus);

            var sales = BuildSyntheticDailySales(skus, today);
            dbContext.DailySales.AddRange(sales);

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        if (!await mongoStore.HasSnapshotsAsync(cancellationToken))
        {
            await mongoStore.InsertSnapshotsAsync(BuildSyntheticSnapshots(now), cancellationToken);
        }

        if (!await mongoStore.HasReviewsAsync(cancellationToken))
        {
            await mongoStore.InsertReviewsAsync(BuildSyntheticReviews(now), cancellationToken);
        }
    }

    private static List<SkuEntity> BuildSyntheticCatalog(DateTime now) =>
    [
        new()
        {
            Id = Guid.Parse("10000000-0000-0000-0000-000000000001"),
            SkuCode = "HV-MAT-2436",
            Name = "HearthVane Anti-Fatigue Kitchen Mat 24x36",
            Category = "Kitchen Mats",
            PrimaryChannel = "Amazon US",
            UnitCostUsd = 9.40m,
            OnHandUnits = 240,
            InboundUnits = 150,
            LeadTimeDays = 14,
            SafetyStockDays = 7,
            TargetCoverDays = 30,
            UpdatedAtUtc = now
        },
        new()
        {
            Id = Guid.Parse("10000000-0000-0000-0000-000000000002"),
            SkuCode = "HV-RUG-3048",
            Name = "HearthVane Chenille Bath Rug 30x48",
            Category = "Bath Rugs",
            PrimaryChannel = "Amazon US",
            UnitCostUsd = 7.80m,
            OnHandUnits = 0,
            InboundUnits = 600,
            LeadTimeDays = 18,
            SafetyStockDays = 7,
            TargetCoverDays = 30,
            UpdatedAtUtc = now
        },
        new()
        {
            Id = Guid.Parse("10000000-0000-0000-0000-000000000003"),
            SkuCode = "HV-PAD-8X10",
            Name = "HearthVane Dual-Surface Felt Rug Pad 8x10",
            Category = "Rug Pads",
            PrimaryChannel = "Amazon US",
            UnitCostUsd = 14.20m,
            OnHandUnits = 195,
            InboundUnits = 0,
            LeadTimeDays = 16,
            SafetyStockDays = 6,
            TargetCoverDays = 30,
            UpdatedAtUtc = now
        },
        new()
        {
            Id = Guid.Parse("10000000-0000-0000-0000-000000000004"),
            SkuCode = "HV-LINER-12",
            Name = "HearthVane Ribbed Cabinet & Drawer Liner 12in",
            Category = "Organization",
            PrimaryChannel = "Amazon US",
            UnitCostUsd = 3.90m,
            OnHandUnits = 740,
            InboundUnits = 400,
            LeadTimeDays = 12,
            SafetyStockDays = 5,
            TargetCoverDays = 30,
            UpdatedAtUtc = now
        },
        new()
        {
            Id = Guid.Parse("10000000-0000-0000-0000-000000000005"),
            SkuCode = "HV-BOWL-LG",
            Name = "HearthVane Weighted Stainless Pet Bowl 64oz",
            Category = "Pet Care",
            PrimaryChannel = "Amazon US",
            UnitCostUsd = 5.60m,
            OnHandUnits = 520,
            InboundUnits = 200,
            LeadTimeDays = 14,
            SafetyStockDays = 6,
            TargetCoverDays = 30,
            UpdatedAtUtc = now
        },
        new()
        {
            Id = Guid.Parse("10000000-0000-0000-0000-000000000006"),
            SkuCode = "HV-STAIR-15",
            Name = "HearthVane Bullnose Stair Treads (15-Pack)",
            Category = "Flooring",
            PrimaryChannel = "Walmart US",
            UnitCostUsd = 16.50m,
            OnHandUnits = 1420,
            InboundUnits = 0,
            LeadTimeDays = 15,
            SafetyStockDays = 7,
            TargetCoverDays = 30,
            UpdatedAtUtc = now
        },
        new()
        {
            Id = Guid.Parse("10000000-0000-0000-0000-000000000007"),
            SkuCode = "HV-DRY-XL",
            Name = "HearthVane Silicone Dish Drying Mat XL",
            Category = "Kitchen Mats",
            PrimaryChannel = "Shopify DTC",
            UnitCostUsd = 4.30m,
            OnHandUnits = 1850,
            InboundUnits = 500,
            LeadTimeDays = 10,
            SafetyStockDays = 5,
            TargetCoverDays = 30,
            UpdatedAtUtc = now
        },
        new()
        {
            Id = Guid.Parse("10000000-0000-0000-0000-000000000008"),
            SkuCode = "HV-BOOT-2PK",
            Name = "HearthVane All-Weather Boot Tray (2-Pack)",
            Category = "Entryway",
            PrimaryChannel = "Amazon US",
            UnitCostUsd = 8.10m,
            OnHandUnits = 310,
            InboundUnits = 0,
            LeadTimeDays = 14,
            SafetyStockDays = 7,
            TargetCoverDays = 30,
            UpdatedAtUtc = now
        }
    ];

    private static List<DailySaleEntity> BuildSyntheticDailySales(List<SkuEntity> skus, DateOnly today)
    {
        var profiles = new Dictionary<string, (int BaseUnits, decimal UnitPrice)>(StringComparer.Ordinal)
        {
            ["HV-MAT-2436"] = (32, 29.99m), // ~7.5 days cover -> Critical
            ["HV-RUG-3048"] = (28, 24.99m), // 0 on hand -> OutOfStock
            ["HV-PAD-8X10"] = (16, 44.99m), // ~12.2 days cover (lead 16) -> Critical
            ["HV-LINER-12"] = (48, 14.99m), // ~15.4 days cover (lead 12 + safety 5 = 17) -> Warning
            ["HV-BOWL-LG"] = (29, 19.99m),  // ~17.9 days cover (lead 14 + safety 6 = 20) -> Warning
            ["HV-STAIR-15"] = (22, 49.99m), // ~64.5 days cover -> Healthy
            ["HV-DRY-XL"] = (34, 16.99m),   // ~54.4 days cover -> Healthy
            ["HV-BOOT-2PK"] = (0, 27.99m),  // Seasonal off-peak -> NoVelocity
        };

        var sales = new List<DailySaleEntity>(skus.Count * 28);

        foreach (var sku in skus)
        {
            var (baseUnits, unitPrice) = profiles[sku.SkuCode];
            if (baseUnits == 0)
            {
                continue;
            }

            for (var dayOffset = 27; dayOffset >= 0; dayOffset--)
            {
                var date = today.AddDays(-dayOffset);
                var weekendBump = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 4 : 0;
                var deterministicWave = ((dayOffset + sku.SkuCode.Length) % 5) - 2;
                var units = Math.Max(1, baseUnits + weekendBump + deterministicWave);

                sales.Add(new DailySaleEntity
                {
                    SkuId = sku.Id,
                    SaleDate = date,
                    UnitsSold = units,
                    RevenueUsd = units * unitPrice
                });
            }
        }

        return sales;
    }

    private static List<ListingSnapshotDocument> BuildSyntheticSnapshots(DateTime now)
    {
        var prevTime = now.AddDays(-2);
        var currTime = now.AddHours(-3);

        return
        [
            // HV-MAT-2436: Rating drop (-0.4 -> Warning) + BuyBoxLost (Critical)
            new()
            {
                SkuCode = "HV-MAT-2436", Channel = "Amazon US", CapturedAtUtc = prevTime,
                PriceUsd = 29.99m, Rating = 4.6m, ReviewCount = 2140, BuyBoxOwned = true, BsrRank = 118,
                Attributes = { ["asin"] = "B0SYNTH001", ["fulfillment"] = "FBA", ["primeEligible"] = "true" }
            },
            new()
            {
                SkuCode = "HV-MAT-2436", Channel = "Amazon US", CapturedAtUtc = currTime,
                PriceUsd = 29.99m, Rating = 4.2m, ReviewCount = 2189, BuyBoxOwned = false, BsrRank = 204,
                Attributes = { ["asin"] = "B0SYNTH001", ["fulfillment"] = "FBA", ["primeEligible"] = "true", ["buyBoxWinner"] = "3P Reseller" }
            },

            // HV-RUG-3048: Price shift (+16%) + BuyBoxLost due to stockout
            new()
            {
                SkuCode = "HV-RUG-3048", Channel = "Amazon US", CapturedAtUtc = prevTime,
                PriceUsd = 24.99m, Rating = 4.5m, ReviewCount = 1650, BuyBoxOwned = true, BsrRank = 190,
                Attributes = { ["asin"] = "B0SYNTH002", ["fulfillment"] = "FBA" }
            },
            new()
            {
                SkuCode = "HV-RUG-3048", Channel = "Amazon US", CapturedAtUtc = currTime,
                PriceUsd = 28.99m, Rating = 4.5m, ReviewCount = 1662, BuyBoxOwned = false, BsrRank = 510,
                Attributes = { ["asin"] = "B0SYNTH002", ["fulfillment"] = "FBA", ["inventoryNote"] = "Suppressed - OOS" }
            },

            // HV-PAD-8X10: Severe rating drop (-0.5 -> Critical)
            new()
            {
                SkuCode = "HV-PAD-8X10", Channel = "Amazon US", CapturedAtUtc = prevTime,
                PriceUsd = 44.99m, Rating = 4.7m, ReviewCount = 980, BuyBoxOwned = true, BsrRank = 84,
                Attributes = { ["asin"] = "B0SYNTH003", ["fulfillment"] = "FBA", ["thickness"] = "0.25in" }
            },
            new()
            {
                SkuCode = "HV-PAD-8X10", Channel = "Amazon US", CapturedAtUtc = currTime,
                PriceUsd = 44.99m, Rating = 4.2m, ReviewCount = 1014, BuyBoxOwned = true, BsrRank = 142,
                Attributes = { ["asin"] = "B0SYNTH003", ["fulfillment"] = "FBA", ["thickness"] = "0.25in" }
            },

            // HV-LINER-12: Price drop (-13.3% -> Warning)
            new()
            {
                SkuCode = "HV-LINER-12", Channel = "Amazon US", CapturedAtUtc = prevTime,
                PriceUsd = 14.99m, Rating = 4.5m, ReviewCount = 3420, BuyBoxOwned = true, BsrRank = 47,
                Attributes = { ["asin"] = "B0SYNTH004", ["fulfillment"] = "FBA" }
            },
            new()
            {
                SkuCode = "HV-LINER-12", Channel = "Amazon US", CapturedAtUtc = currTime,
                PriceUsd = 12.99m, Rating = 4.5m, ReviewCount = 3451, BuyBoxOwned = true, BsrRank = 41,
                Attributes = { ["asin"] = "B0SYNTH004", ["fulfillment"] = "FBA", ["promo"] = "Lightning Deal" }
            },

            // Stable listings
            new()
            {
                SkuCode = "HV-BOWL-LG", Channel = "Amazon US", CapturedAtUtc = prevTime,
                PriceUsd = 19.99m, Rating = 4.8m, ReviewCount = 890, BuyBoxOwned = true, BsrRank = 310,
                Attributes = { ["asin"] = "B0SYNTH005", ["fulfillment"] = "FBA" }
            },
            new()
            {
                SkuCode = "HV-BOWL-LG", Channel = "Amazon US", CapturedAtUtc = currTime,
                PriceUsd = 19.99m, Rating = 4.8m, ReviewCount = 905, BuyBoxOwned = true, BsrRank = 298,
                Attributes = { ["asin"] = "B0SYNTH005", ["fulfillment"] = "FBA" }
            },
            new()
            {
                SkuCode = "HV-STAIR-15", Channel = "Walmart US", CapturedAtUtc = prevTime,
                PriceUsd = 49.99m, Rating = 4.6m, ReviewCount = 410, BuyBoxOwned = true, BsrRank = 62,
                Attributes = { ["wfsItemId"] = "WM-99812", ["fulfillment"] = "WFS" }
            },
            new()
            {
                SkuCode = "HV-STAIR-15", Channel = "Walmart US", CapturedAtUtc = currTime,
                PriceUsd = 49.99m, Rating = 4.6m, ReviewCount = 418, BuyBoxOwned = true, BsrRank = 59,
                Attributes = { ["wfsItemId"] = "WM-99812", ["fulfillment"] = "WFS" }
            },
            new()
            {
                SkuCode = "HV-DRY-XL", Channel = "Shopify DTC", CapturedAtUtc = prevTime,
                PriceUsd = 16.99m, Rating = 4.7m, ReviewCount = 275, BuyBoxOwned = true,
                Attributes = { ["storefront"] = "hearthvane.example", ["bundleEligible"] = "true" }
            },
            new()
            {
                SkuCode = "HV-DRY-XL", Channel = "Shopify DTC", CapturedAtUtc = currTime,
                PriceUsd = 16.99m, Rating = 4.7m, ReviewCount = 281, BuyBoxOwned = true,
                Attributes = { ["storefront"] = "hearthvane.example", ["bundleEligible"] = "true" }
            },
            new()
            {
                SkuCode = "HV-BOOT-2PK", Channel = "Amazon US", CapturedAtUtc = prevTime,
                PriceUsd = 27.99m, Rating = 4.4m, ReviewCount = 195, BuyBoxOwned = true, BsrRank = 1840,
                Attributes = { ["asin"] = "B0SYNTH008", ["season"] = "Winter" }
            },
            new()
            {
                SkuCode = "HV-BOOT-2PK", Channel = "Amazon US", CapturedAtUtc = currTime,
                PriceUsd = 27.99m, Rating = 4.4m, ReviewCount = 195, BuyBoxOwned = true, BsrRank = 1910,
                Attributes = { ["asin"] = "B0SYNTH008", ["season"] = "Winter" }
            }
        ];
    }

    private static List<ProductReviewDocument> BuildSyntheticReviews(DateTime now) =>
    [
        // HV-MAT-2436 — cluster around edge curling & slipping
        new() { SkuCode = "HV-MAT-2436", Channel = "Amazon US", Rating = 2, Title = "Corners keep curling up", Body = "Comfortable cushion, but the edges curl up after a week and became a tripping hazard.", ReviewedAtUtc = now.AddDays(-1) },
        new() { SkuCode = "HV-MAT-2436", Channel = "Amazon US", Rating = 1, Title = "Slides on hardwood", Body = "The bottom backing slips every time I step near the sink on sealed wood floors.", ReviewedAtUtc = now.AddDays(-2) },
        new() { SkuCode = "HV-MAT-2436", Channel = "Amazon US", Rating = 2, Title = "Won't lay flat", Body = "Came tightly rolled in the box and the corners lift no matter how many heavy books I stack.", ReviewedAtUtc = now.AddDays(-3) },
        new() { SkuCode = "HV-MAT-2436", Channel = "Amazon US", Rating = 2, Title = "Slippery backing", Body = "Nice thickness, yet it slides across porcelain kitchen tile effortlessly.", ReviewedAtUtc = now.AddDays(-4) },
        new() { SkuCode = "HV-MAT-2436", Channel = "Amazon US", Rating = 3, Title = "Strong rubber smell at first", Body = "Took four days in the garage for the chemical odor to air out.", ReviewedAtUtc = now.AddDays(-5) },
        new() { SkuCode = "HV-MAT-2436", Channel = "Amazon US", Rating = 5, Title = "Saves my knees", Body = "Super supportive while cooking dinner.", ReviewedAtUtc = now.AddDays(-2) },

        // HV-PAD-8X10 — cluster around odor & sizing
        new() { SkuCode = "HV-PAD-8X10", Channel = "Amazon US", Rating = 1, Title = "Overwhelming chemical odor", Body = "Opened the plastic wrap and the rubber smell filled the entire living room.", ReviewedAtUtc = now.AddDays(-1) },
        new() { SkuCode = "HV-PAD-8X10", Channel = "Amazon US", Rating = 2, Title = "Smaller than listed dimensions", Body = "Ordered 8x10 and it measured 4 inches shorter than my rug on both sides.", ReviewedAtUtc = now.AddDays(-2) },
        new() { SkuCode = "HV-PAD-8X10", Channel = "Amazon US", Rating = 2, Title = "Heavy fumes for days", Body = "Had to leave windows open because the odor gave me a headache.", ReviewedAtUtc = now.AddDays(-3) },
        new() { SkuCode = "HV-PAD-8X10", Channel = "Amazon US", Rating = 2, Title = "Backed layer started peeling", Body = "When I shifted the rug to vacuum, pieces of the grip backing peeled off.", ReviewedAtUtc = now.AddDays(-5) },
        new() { SkuCode = "HV-PAD-8X10", Channel = "Amazon US", Rating = 5, Title = "Zero movement", Body = "Keeps our wool area rug anchored.", ReviewedAtUtc = now.AddDays(-4) },

        // HV-RUG-3048 — stitching/durability & slipping
        new() { SkuCode = "HV-RUG-3048", Channel = "Amazon US", Rating = 2, Title = "Fraying after first wash", Body = "Followed cold wash instructions and the edge stitching started tearing.", ReviewedAtUtc = now.AddDays(-2) },
        new() { SkuCode = "HV-RUG-3048", Channel = "Amazon US", Rating = 2, Title = "Slips on wet bathroom tile", Body = "Soft plush top, but the rubber bottom still slides slightly when floor is damp.", ReviewedAtUtc = now.AddDays(-4) },
        new() { SkuCode = "HV-RUG-3048", Channel = "Amazon US", Rating = 5, Title = "Very absorbent", Body = "Dries fast and looks clean.", ReviewedAtUtc = now.AddDays(-3) },

        // HV-LINER-12 — curling & packaging creases
        new() { SkuCode = "HV-LINER-12", Channel = "Amazon US", Rating = 3, Title = "Hard to unroll flat", Body = "The end of the roll curls tightly and took effort to lay flat in pantry shelves.", ReviewedAtUtc = now.AddDays(-2) },
        new() { SkuCode = "HV-LINER-12", Channel = "Amazon US", Rating = 2, Title = "Arrived crushed and creased", Body = "Box was damaged in transit and left permanent creases across half the roll.", ReviewedAtUtc = now.AddDays(-6) },
        new() { SkuCode = "HV-LINER-12", Channel = "Amazon US", Rating = 5, Title = "Easy to trim", Body = "Cut cleanly with kitchen scissors.", ReviewedAtUtc = now.AddDays(-1) },

        // HV-BOWL-LG — mostly positive
        new() { SkuCode = "HV-BOWL-LG", Channel = "Amazon US", Rating = 3, Title = "Slightly smaller than expected", Body = "Fits fine for medium dogs, size feels closer to 56oz than 64oz.", ReviewedAtUtc = now.AddDays(-5) },
        new() { SkuCode = "HV-BOWL-LG", Channel = "Amazon US", Rating = 5, Title = "Heavy and solid", Body = "Our golden retriever cannot push this bowl across the floor.", ReviewedAtUtc = now.AddDays(-1) },

        // HV-STAIR-15
        new() { SkuCode = "HV-STAIR-15", Channel = "Walmart US", Rating = 2, Title = "Two treads arrived bent", Body = "Packaging was torn on one corner so two treads were bent.", ReviewedAtUtc = now.AddDays(-3) },
        new() { SkuCode = "HV-STAIR-15", Channel = "Walmart US", Rating = 5, Title = "Great traction", Body = "Stays firmly in place on oak stairs.", ReviewedAtUtc = now.AddDays(-2) },

        // HV-DRY-XL
        new() { SkuCode = "HV-DRY-XL", Channel = "Shopify DTC", Rating = 5, Title = "Easy to rinse", Body = "High ridges keep glasses dry.", ReviewedAtUtc = now.AddDays(-2) }
    ];
}
