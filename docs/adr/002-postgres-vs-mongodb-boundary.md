# ADR 002: PostgreSQL vs. MongoDB Data Ownership Boundary

- **Status:** Accepted
- **Date:** 2026-12-01

## Context
Omnichannel seller operations combine two very different workloads:
1. Strict numeric inventory accounting, daily sales ledgers, and lead-time math requiring ACID transactions and fast range aggregations.
2. External marketplace listing scrapes/feeds and customer reviews whose payload shape varies across channels (Amazon ASIN/BSR/Buy Box vs. Walmart WFS vs. Shopify) and grows rapidly over time.

## Decision
- **PostgreSQL** owns: `skus`, `daily_sales`, `inventory_adjustments`.
  - Enforces foreign keys, non-negative constraints (`CHECK (on_hand_units >= 0)`), and a unique composite index on `(sku_id, sale_date)` for fast trailing-window scans.
- **MongoDB** owns: `listing_snapshots`, `product_reviews`.
  - Stores channel-specific attributes without schema migrations on every marketplace API change.
  - Uses compound index `{ skuCode: 1, channel: 1, capturedAtUtc: -1 }` for latest-two snapshot diffing and a 180-day TTL index on `capturedAtUtc`.

## Tradeoffs
- Cross-store joins happen in application service orchestration keyed by immutable `SkuCode` rather than SQL joins.
- Worth the small orchestration layer because neither store is forced outside its strength.
