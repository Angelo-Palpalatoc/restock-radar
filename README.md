# Restock Radar

An omnichannel e-commerce inventory forecasting, listing health regression, and customer review complaint console built with **ASP.NET Core 8**, **React + TypeScript**, **PostgreSQL**, and **MongoDB** — constructed end-to-end using **AI-DLC** (Inception → Construction → Operations) and **Test-Driven Development (TDD)**.

## Why This Exists
High-volume Amazon U.S. private-label brands expanding into omnichannel retail lose margin from two quiet operational issues:
1. **Preventable stockouts** that tank Best Sellers Rank (BSR) and Buy Box share because reorder alerts ignore supplier lead times or average only non-zero sales days.
2. **Silent listing & batch regressions** (sudden rating drops, Buy Box loss, or recurring product defect complaints like backing slipping / edges curling) that take days to notice manually.

Restock Radar gives supply-chain and brand ops teams one morning view across transactional inventory state (**PostgreSQL**) and schema-flexible marketplace snapshots & reviews (**MongoDB**).

> **Data Ethics Note:** All catalog SKUs, sales histories, snapshots, and reviews use a deterministic synthetic home-goods dataset (*HearthVane Home*). Zero third-party trademarks or scraped Amazon data are used. See [ADR 003](docs/adr/003-amazon-sp-api-ingestion-path.md) for the production Amazon SP-API adapter path.

---

## Architecture

```mermaid
flowchart LR
  UI["React + TypeScript (Vite)\nOps Console"] -->|REST / OpenAPI| API["ASP.NET Core 8 Web API\nSerilog · /health · ProblemDetails"]
  API --> PG[("PostgreSQL 16 (EF Core)\nskus · daily_sales · inventory_adjustments\nComposite index (sku_id, sale_date)")]
  API --> MG[("MongoDB 7\nlisting_snapshots (180d TTL)\nproduct_reviews")]
  API --> DOM["RestockRadar.Domain\nPure TDD Calculators\n(Forecast · Diff · Theme Radar)"]
```

### Polyglot Data Boundary ([ADR 002](docs/adr/002-postgres-vs-mongodb-boundary.md))
| Store | Owns | Why |
|---|---|---|
| **PostgreSQL** | `skus`, `daily_sales`, `inventory_adjustments` | ACID transactional stock updates, `CHECK` constraints against negative inventory, and unique composite index `(sku_id, sale_date)` for trailing-window velocity scans. |
| **MongoDB** | `listing_snapshots`, `product_reviews` | Append-only, schema-flexible omnichannel attributes (Amazon ASIN/BSR/Buy Box, Walmart WFS, Shopify DTC) with compound diff lookup index and native 180-day TTL expiry. |

---

## AI-DLC & TDD Proof in This Repo
- **AI-DLC Artifacts:**
  - [Inception — Business Intent](aidlc/01-inception/intent.md)
  - [Inception — Functional & Non-Functional Requirements](aidlc/01-inception/requirements.md)
  - [Inception — Units of Work](aidlc/01-inception/units-of-work.md)
  - [Construction — Domain Model](aidlc/02-construction/domain-model.md)
  - [Operations — Deploy & Monitor Runbook](aidlc/03-operations/deploy-and-monitor.md)
  - [Prompts, Decisions & Human Overrides](aidlc/prompts-and-decisions.md) *(where engineering judgment overrode default AI suggestions)*
- **ADRs & Benchmarks:** [Stack & Layout](docs/adr/001-stack-and-project-layout.md) · [Postgres vs. MongoDB](docs/adr/002-postgres-vs-mongodb-boundary.md) · [Amazon SP-API Ingestion Path](docs/adr/003-amazon-sp-api-ingestion-path.md) · [Postgres `EXPLAIN ANALYZE` Benchmarks](docs/perf.md)
- **TDD Commit History:** Check `git log --oneline` — domain specs were committed failing (`test(domain): ... (red)`) prior to implementing the pure domain calculators (`feat(domain): ... (green)`).

---

## Quick Start (Local)

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Node.js 20+
- Docker Desktop (for local PostgreSQL, MongoDB, and Testcontainers)

### 1. Start PostgreSQL & MongoDB
```bash
docker compose up -d
```

### 2. Run the ASP.NET Core 8 API
```bash
dotnet run --project src/RestockRadar.Api
```
The API applies EF Core migrations and seeds the synthetic catalog idempotently on startup:
- API base URL: `http://localhost:5080`
- OpenAPI / Swagger UI: `http://localhost:5080/swagger`
- Readiness health probe (Postgres + MongoDB): `http://localhost:5080/health`

### 3. Run the React Ops Console
```bash
cd web
npm install
npm run dev
```
Open `http://localhost:5173`.

---

## Running Tests & Verification

```bash
# 1. Pure domain unit tests (zero IO, runs in <1s)
dotnet test tests/RestockRadar.Domain.Tests

# 2. Full API integration tests (spins up real Postgres 16 + MongoDB 7 via Testcontainers)
dotnet test tests/RestockRadar.Api.IntegrationTests

# 3. Frontend typecheck, Vitest component tests, and production build
cd web
npm run typecheck
npm test
npm run build
```

---

## API Endpoints
| Method | Endpoint | Purpose |
|---|---|---|
| `GET` | `/health`, `/health/live` | Readiness (Postgres + MongoDB) and liveness probes |
| `GET` | `/api/dashboard?windowDays=14` | Portfolio KPIs, restock forecasts, listing regression alerts, review themes |
| `GET` | `/api/skus/{skuCode}?windowDays=14` | SKU drill-down: 28-day sales, adjustment log, Mongo snapshots, review clusters |
| `POST` | `/api/skus/{skuCode}/inventory-adjustments` | Transactional stock adjustment with audit record & live risk recalculation |
| `POST` | `/api/skus/{skuCode}/snapshots` | Append new marketplace snapshot in MongoDB and return detected regressions |
