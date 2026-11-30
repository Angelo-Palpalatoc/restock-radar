# Restock Radar

Internal omnichannel e-commerce operations console for inventory restock forecasting, marketplace listing regression alerts, and customer review complaint clustering.

Built with **ASP.NET Core 8**, **React + TypeScript**, **PostgreSQL**, and **MongoDB**.

**Live read-only demo:** [restock-radar-psi.vercel.app](https://restock-radar-psi.vercel.app/) · [Walkthrough](docs/walkthrough.md)

## Features
- **Restock Forecasting (TDD):** Trailing velocity (counting zero-sale days), days of cover, reorder point with supplier lead time + safety stock, and net recommended PO units after inbound inventory.
- **Transactional Inventory Adjustments (local Development):** Row-locked (`SELECT ... FOR UPDATE`) PostgreSQL updates with audit log and live risk recalculation. Public deployments are read-only.
- **Listing Regression Detection:** Diffs versioned MongoDB snapshots per `(skuCode, channel)` to catch Buy Box loss, rating drops (`>= 0.2`), and price shifts (`>= 10%`).
- **Review Complaint Radar:** Groups `<= 3`-star reviews into actionable defect themes (slipping, edge curling, odor, sizing, durability, packaging) using a deterministic analyzer behind `IReviewThemeAnalyzer`.
- **Ops Dashboard:** Search, risk & channel filters, sortable SKU table, SKU drill-down drawer with sales sparkline, and live `/health` status for Postgres + MongoDB.

## Stack & Docs
- **Backend:** ASP.NET Core 8 Minimal APIs, EF Core 8 (Npgsql), `MongoDB.Driver`, Serilog JSON logging, rate-limited writes, OpenAPI (`/swagger`), `/health` probes.
- **Frontend:** React 19, TypeScript, Vite, Vitest + React Testing Library (no heavy UI kit).
- **Tests:** xUnit pure domain tests (`19` cases) + Testcontainers integration tests against real Postgres 16 and MongoDB 7 + Vitest component tests (`7` cases).
- **Docs:** [Demo Walkthrough](docs/walkthrough.md) · [Architecture & Operations](docs/architecture.md) · [Postgres `EXPLAIN ANALYZE` Benchmarks](docs/perf.md) · [AI-DLC Notes & Overrides](aidlc/notes.md)

> Synthetic data only (*HearthVane Home*, `HV-*` SKUs) — no scraped marketplace data or third-party brand assets.

## Local Setup

```bash
# 1. Start PostgreSQL 16 + MongoDB 7
docker compose up -d

# 2. Run the ASP.NET Core 8 API (applies migrations + seeds demo data in Development)
dotnet run --project src/RestockRadar.Api
# API: http://localhost:5080 | Swagger: /swagger | Health: /health

# 3. Run the React dashboard
cd web
npm install
npm run dev
# UI: http://localhost:5173
```

## Verification

```bash
dotnet build RestockRadar.sln --configuration Release
dotnet test tests/RestockRadar.Domain.Tests --configuration Release
dotnet test tests/RestockRadar.Api.IntegrationTests --configuration Release

cd web
npm run typecheck
npm test
npm run build
```

## API Endpoints
| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/health`, `/health/live` | Readiness (Postgres + MongoDB) and liveness probes |
| `GET` | `/api/dashboard?windowDays=14` | Portfolio KPIs, SKU forecasts, listing alerts, review themes |
| `GET` | `/api/skus/{skuCode}?windowDays=14` | SKU drill-down: daily sales, adjustments, snapshots, reviews |
| `POST` | `/api/skus/{skuCode}/inventory-adjustments` | Development only: row-locked stock adjustment + audit record |
| `POST` | `/api/skus/{skuCode}/snapshots` | Development only: append MongoDB listing snapshot + return detected regressions |

Both `POST` endpoints return HTTP 403 outside Development. The public demo uses synthetic data and serves read-only dashboard and SKU views.
