# Architecture & Operations Notes

## Project Layout
Kept intentionally lean — three backend projects plus a standalone Vite frontend (no MediatR, AutoMapper, or 6-project ceremony):

```text
src/
  RestockRadar.Domain/          # Pure C# calculators (forecasting, snapshot diff, review themes)
  RestockRadar.Infrastructure/  # EF Core + Npgsql (Postgres), MongoDB.Driver, seeder, ops service
  RestockRadar.Api/             # ASP.NET Core 8 Minimal APIs, validation, Serilog JSON, /health
tests/
  RestockRadar.Domain.Tests/           # Fast zero-IO xUnit specs
  RestockRadar.Api.IntegrationTests/   # WebApplicationFactory + Testcontainers (Postgres + Mongo)
web/                                   # React 19 + TypeScript + Vite + Vitest
```

## Why Both PostgreSQL and MongoDB
- **PostgreSQL (`skus`, `daily_sales`, `inventory_adjustments`):** Owns numeric inventory counts, daily sales rollups, and audit logs. Enforces non-negative `CHECK` constraints, row-level locking (`SELECT ... FOR UPDATE`) on stock adjustments, and a unique composite index on `(sku_id, sale_date)` for trailing-window velocity queries (see [perf.md](perf.md)).
- **MongoDB (`listing_snapshots`, `product_reviews`):** Owns append-only marketplace snapshots and raw customer reviews whose attributes vary by channel (Amazon ASIN/BSR/Buy Box, Walmart WFS, Shopify DTC). Uses compound index `{ SkuCode: 1, Channel: 1, CapturedAtUtc: -1 }` for latest-two snapshot diffing and a 180-day TTL index on `CapturedAtUtc` created unconditionally on startup.

Cross-store reads join in `OperationsService` by `SkuCode` in two batched queries (zero N+1 queries on `/api/dashboard`).

## Synthetic Data & Amazon SP-API Path
Scraping Amazon storefront pages violates Amazon's ToS, so v1 uses a deterministic synthetic home-goods catalog (*HearthVane Home*, `HV-*` SKUs). Seeding is idempotent and runs when `AutoMigrateAndSeed=true` (enabled in local Development and for the initial hosted demo setup).

All snapshot and review persistence sits behind `IMarketplaceSnapshotStore`. To connect production seller feeds later, add a scheduled `BackgroundService` that polls Amazon SP-API (FBA Inventory, Catalog Items, Pricing, Orders) with LWA OAuth token refresh and `429` backoff, writing daily order rollups to Postgres and listing snapshots to MongoDB.

## Deployment & Monitoring
- **Frontend (`web/`):** Vercel (`Root Directory: web`, `Build Command: npm run build`, `Output Directory: dist`). Set `VITE_API_BASE_URL` to the API URL.
- **API (`src/RestockRadar.Api/Dockerfile`):** Multi-stage `.NET 8` container running as non-root `USER app` (deployable to Render, Fly.io, or Azure Container Apps).
- **Databases:** Supabase (PostgreSQL) + MongoDB Atlas M0.
- **Config:** Non-Development environments fail fast if `ConnectionStrings__Postgres` or `Mongo__ConnectionString` is missing, and default `AutoMigrateAndSeed` and `EnableSwagger` to `false`.
- **Public demo access:** Both API `POST` endpoints return HTTP 403 outside Development; the production frontend shows a read-only notice in place of the adjustment form. `Cors__AllowedOrigins` lists browser origins allowed to read the API. CORS does not authorize direct API writes.
- **Health & Logs:** `GET /health/live` (liveness), `GET /health` (Postgres + MongoDB readiness), and structured JSON request logs via Serilog.
