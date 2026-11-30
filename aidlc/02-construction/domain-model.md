# AI-DLC Construction — Domain Model & Storage Split

## Bounded Context: Inventory & Marketplace Ops

### PostgreSQL (System of Record — Relational & Transactional)
- **`Sku`**: `Id (Guid)`, `SkuCode (string, unique)`, `Name`, `Category`, `Channel`, `UnitCostUsd`, `OnHandUnits`, `InboundUnits`, `LeadTimeDays`, `SafetyStockDays`, `TargetCoverDays`, `UpdatedAtUtc`
- **`DailySale`**: `Id (long)`, `SkuId (FK)`, `SaleDate (DateOnly)`, `UnitsSold (int)`, `RevenueUsd (decimal)`
  - Unique composite index on `(SkuId, SaleDate)` serves both idempotent daily ingestion and index-only trailing-window velocity scans.
- **`InventoryAdjustment`**: `Id (long)`, `SkuId (FK)`, `DeltaUnits (int)`, `Reason (string)`, `CreatedAtUtc`

### MongoDB (Document Store — Versioned Snapshots & Unstructured Reviews)
- **`listing_snapshots`**: Append-only documents per `(skuCode, channel, capturedAtUtc)` capturing marketplace attributes that vary across Amazon, Walmart, and Shopify (e.g., `buyBoxOwned`, `bsrRank`, `priceUsd`, `rating`, `reviewCount`, `attributes` dictionary).
  - Compound index: `{ skuCode: 1, channel: 1, capturedAtUtc: -1 }`
  - TTL index on `capturedAtUtc` (180 days) to prevent unbounded raw-snapshot growth.
- **`product_reviews`**: Raw customer review payloads (`skuCode`, `channel`, `rating`, `title`, `body`, `verifiedPurchase`, `reviewedAtUtc`, `channelMetadata`).
  - Compound index: `{ skuCode: 1, rating: 1, reviewedAtUtc: -1 }`

## Pure Domain Services (`RestockRadar.Domain`)
Zero EF Core, zero MongoDB driver, zero HTTP references:
- `RestockForecastCalculator.Evaluate(SkuForecastInput input, IReadOnlyList<DailySaleSample> sales, DateOnly asOfDate, int windowDays = 14)`
- `ListingSnapshotDiffer.DetectRegressions(ListingSnapshotRecord previous, ListingSnapshotRecord current)`
- `DeterministicReviewThemeAnalyzer.Analyze(IReadOnlyList<ReviewRecord> reviews)`
