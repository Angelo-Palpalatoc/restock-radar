# Database Performance & Query Plan Benchmark

Measured directly against **PostgreSQL 16 (`postgres:16-alpine`)** on a realistic mid-sized seller workload: **500 SKUs × 365 days = 182,500 rows** in `daily_sales`.

## Hot Query: Trailing 14-Day Velocity Scan
```sql
SELECT sale_date, units_sold
FROM daily_sales
WHERE sku_id = $1
  AND sale_date >= $2
  AND sale_date <= $3;
```

## Measured Results (`EXPLAIN (ANALYZE, BUFFERS)`)

| Strategy | Plan Node | Execution Time | Speedup | Buffers Touched | Heap Fetches |
|---|---|---:|---:|---:|---:|
| Baseline (no composite index) | `Seq Scan` (182,486 rows filtered out) | `15.596 ms` | 1× | 1,521 reads | Full table |
| **Shipped:** `UNIQUE (sku_id, sale_date)` | `Bitmap Index Scan` + `Bitmap Heap Scan` | `0.177 ms` | **88×** | 17 reads | 14 blocks |
| Covering: `UNIQUE (sku_id, sale_date) INCLUDE (units_sold)` | `Index Only Scan` | `0.103 ms` | **151×** | 1 hit + 3 reads | **0** |

## Raw Plans

### 1. Baseline (No Composite Index)
```text
Seq Scan on bench_daily_sales  (cost=0.00..4714.75 rows=14 width=8) (actual time=0.027..15.577 rows=14 loops=1)
  Filter: ((sale_date >= '2026-11-17'::date) AND (sale_date <= '2026-11-30'::date) AND (sku_id = '10000000-0000-0000-0000-000000000042'::uuid))
  Rows Removed by Filter: 182486
  Buffers: local read=1521 written=1023
Execution Time: 15.596 ms
```

### 2. Shipped Composite Index (`ux_daily_sales_sku_id_sale_date`)
```text
Bitmap Heap Scan on bench_daily_sales  (cost=4.60..56.81 rows=14 width=8) (actual time=0.065..0.121 rows=14 loops=1)
  Recheck Cond: ((sku_id = '10000000-0000-0000-0000-000000000042'::uuid) AND (sale_date >= '2026-11-17'::date) AND (sale_date <= '2026-11-30'::date))
  Heap Blocks: exact=14
  Buffers: local read=17
  ->  Bitmap Index Scan on ux_bench_sku_date  (cost=0.00..4.59 rows=14 width=0) (actual time=0.053..0.053 rows=14 loops=1)
Execution Time: 0.177 ms
```

### 3. Next-Step Optimization: Covering Index (`INCLUDE (units_sold)`)
```text
Index Only Scan using ux_bench_sku_date_covering on bench_daily_sales  (cost=0.42..4.73 rows=14 width=8) (actual time=0.039..0.040 rows=14 loops=1)
  Index Cond: ((sku_id = '10000000-0000-0000-0000-000000000042'::uuid) AND (sale_date >= '2026-11-17'::date) AND (sale_date <= '2026-11-30'::date))
  Heap Fetches: 0
  Buffers: local hit=1 read=3
Execution Time: 0.103 ms
```

## Portfolio-Level Access Patterns
- **Zero N+1 queries:** `GET /api/dashboard` fetches all SKUs in 1 query and all trailing-window `daily_sales` in 1 batched range query, then computes forecasts in memory.
- **MongoDB indexing:** `listing_snapshots` uses `{ skuCode: 1, channel: 1, capturedAtUtc: -1 }` for latest-two snapshot diffing plus a **180-day TTL index** on `capturedAtUtc` so raw marketplace payloads never grow unbounded.
- **Scale path (>10M rows):** Upgrade `ux_daily_sales_sku_id_sale_date` with `INCLUDE (units_sold)` (Npgsql `.IncludeProperties(...)`) and range-partition `daily_sales` by `sale_date` (monthly partitions) so old years can be dropped without vacuum overhead.
