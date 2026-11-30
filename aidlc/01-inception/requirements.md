# AI-DLC Inception — Functional & Non-Functional Requirements

## Functional Requirements

### FR-1: Restock Forecasting & Risk Classification
- Given a SKU's `OnHandUnits`, `InboundUnits`, `LeadTimeDays`, `SafetyStockDays`, and trailing daily unit sales (default 14-day window, configurable 7–90 days):
  - Compute `AverageDailySales` across the requested window (treating missing days as 0 sales).
  - Compute `DaysOfCover = OnHandUnits / AverageDailySales` (or `null` / infinite when average daily sales = 0).
  - Compute `ReorderPoint = ceil(AverageDailySales * (LeadTimeDays + SafetyStockDays))`.
  - Compute `RecommendedOrderUnits = max(0, ReorderPoint + ceil(AverageDailySales * TargetCoverDays) - (OnHandUnits + InboundUnits))` where default `TargetCoverDays = 30`.
  - Classify risk:
    - `OutOfStock` when `OnHandUnits == 0`
    - `Critical` when `DaysOfCover <= LeadTimeDays`
    - `Warning` when `DaysOfCover <= LeadTimeDays + SafetyStockDays`
    - `Healthy` otherwise (or `NoVelocity` when `AverageDailySales == 0` and `OnHandUnits > 0`).

### FR-2: Listing Snapshot Diffing (MongoDB)
- Persist versioned marketplace snapshots per SKU (`skuCode`, `channel`, `capturedAtUtc`, `priceUsd`, `rating`, `reviewCount`, `buyBoxOwned`, `attributes`).
- Compare the latest snapshot against the immediately preceding snapshot for the same `(skuCode, channel)` and emit structured alerts when:
  - Rating drops by `>= 0.2` stars
  - Price changes by `>= 10%`
  - `buyBoxOwned` flips from `true` to `false`

### FR-3: Review Complaint Radar
- Store raw customer review documents in MongoDB with flexible channel metadata.
- Group negative reviews (`rating <= 3`) by actionable defect themes (e.g., `Slipping / Grip Failure`, `Edge Curling / Warping`, `Odor / Off-Gassing`, `Sizing / Fit Mismatch`, `Durability / Stitching`, `Packaging / Damage`).
- Abstract summarization behind `IReviewThemeAnalyzer` with a deterministic rule-based analyzer enabled by default so the system degrades gracefully with zero external LLM dependency.

### FR-4: Operations Dashboard
- Single-page React + TypeScript operations console displaying:
  - Portfolio KPI bar (SKUs at risk, total recommended reorder units, active listing regressions, negative review share).
  - Filterable/sortable SKU inventory & restock table with drill-down drawer showing 14-day sales sparkline, snapshot diff history, and top complaint themes.
  - Interactive reorder simulator / inventory adjustment to verify live Postgres persistence.

## Non-Functional Requirements
- **TDD first:** All forecasting, risk classification, snapshot diffing, and review theme clustering rules must be verified by unit tests written prior to implementation.
- **Data boundary clarity:** Relational transactional state in PostgreSQL (EF Core migrations, composite index on `(sku_id, sale_date)`); schema-flexible snapshots & raw reviews in MongoDB with TTL index on raw snapshots.
- **Observability:** Structured JSON logging (Serilog), `/health` liveness + readiness checks covering both Postgres and MongoDB, and OpenAPI/Swagger specification.
- **One-command local setup:** `docker compose up -d` starts Postgres and MongoDB with healthchecks; API seeds realistic synthetic data idempotently on startup in Development/Demo mode.
