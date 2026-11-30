# AI-DLC Inception — Units of Work

| Unit | Scope | Verification Gate |
|---|---|---|
| **UOW-1: Domain Core (TDD)** | `RestockForecastCalculator`, `ListingSnapshotDiffer`, `DeterministicReviewThemeAnalyzer`, value objects & invariants | `dotnet test` — 100% pass on Red→Green→Refactor xUnit suite covering zero-sales, stockout, inbound supply, and diff threshold edge cases |
| **UOW-2: Polyglot Persistence** | EF Core + Npgsql schema (`skus`, `daily_sales`, `inventory_adjustments`) with `(sku_id, sale_date)` composite index + MongoDB collections (`listing_snapshots`, `product_reviews`) with compound & TTL indexes + idempotent seeder | Migrations apply cleanly; Testcontainers integration tests verify real Postgres + MongoDB queries |
| **UOW-3: Web API & Observability** | ASP.NET Core 8 Minimal/Controller APIs, OpenAPI/Swagger, ProblemDetails error handling, Serilog JSON logs, `/health` DB probes, input validation | Integration tests via `WebApplicationFactory` pass; OpenAPI spec builds cleanly |
| **UOW-4: React Ops Console** | Vite + React + TypeScript dashboard consuming typed API client, KPI cards, risk filter, SKU detail drawer, inventory update action | `npm run typecheck`, `npm test` (Vitest + RTL), `npm run build`, keyboard/a11y check |
| **UOW-5: Delivery & Perf Proof** | GitHub Actions CI, Dockerfiles, live deployment, `docs/perf.md` with Postgres `EXPLAIN ANALYZE` | Green CI pipeline + live URL verified end-to-end |
