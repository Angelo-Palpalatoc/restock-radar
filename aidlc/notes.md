# AI-DLC Working Notes & Overrides

How this project was scoped, built with coding assistants for speed, and where manual engineering calls overrode generated defaults.

## Core Requirements (v1)
- **Restock forecasting:** Compute trailing moving-average daily sales (`windowDays`, default 14), `DaysOfCover`, `ReorderPoint = ceil(avgDailySales * (leadTime + safetyStock))`, and `RecommendedOrderUnits` net of on-hand + inbound stock. Classify into `OutOfStock`, `Critical`, `Warning`, `Healthy`, and `NoVelocity`.
- **Listing regression detection:** Compare the two latest MongoDB snapshots per `(skuCode, channel)` and flag rating drops `>= 0.2` (`Critical` at `>= 0.5`), price shifts `>= 10%`, and Buy Box loss.
- **Review complaint radar:** Cluster `<= 3`-star reviews by recurring home-goods defect themes behind `IReviewThemeAnalyzer`, with a fast deterministic default so `GET` paths never block on an external LLM.
- **Ops console:** Single-page React + TypeScript dashboard with search, risk/channel filters, sortable columns, SKU detail drawer, sales sparkline, and live inventory adjustments backed by Postgres in Development. The public demo is read-only.

## Engineering Overrides (Where I Changed the AI's Default)
1. **Skipped Clean Architecture + MediatR boilerplate:** Kept the backend to 3 projects (`Domain`, `Infrastructure`, `Api`) with direct mapping methods instead of adding MediatR/AutoMapper indirection for an internal ops tool.
2. **Counted missing sales days as zero:** Instead of averaging only rows returned from `daily_sales`, `RestockForecastCalculator` divides window units by `windowDays`. Averaging only non-zero rows inflates velocity for slow-moving SKUs and causes over-ordering. Locked this down in xUnit tests first.
3. **Added `SELECT ... FOR UPDATE` + `checked(...)` on stock updates:** Replaced an unlocked EF Core read-modify-write in `AdjustInventoryAsync` with a Postgres row lock inside a transaction so concurrent stock adjustments cannot drop updates or push inventory negative.
4. **Decoupled MongoDB indexes from demo seeding:** Moved `EnsureIndexesAsync()` out of `DemoDataSeeder` so compound and 180-day TTL indexes are always created on startup even when `AutoMigrateAndSeed=false` in production.
5. **Replaced `.Contains(...)` with word-boundary regexes:** Naive substring matching flagged `"out of the box"` as `Packaging / Damage` and `"nothing"` as `"thin"`. Switched `DeterministicReviewThemeAnalyzer` to compiled `\b...\b` regexes with regression tests.
6. **Kept external LLM calls off hot `GET` requests:** Shipped `DeterministicReviewThemeAnalyzer` as the default `IReviewThemeAnalyzer` implementation so dashboard reads stay sub-5ms and never fail when an API key is missing or rate-limited.
