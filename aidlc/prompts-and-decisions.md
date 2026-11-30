# AI-DLC Prompts, Decisions & Human Overrides

This log captures where engineering judgment overrode default AI scaffolding choices during construction.

## Override 1: Rejected 6-project "Clean Architecture" + MediatR boilerplate
- **Default proposal:** Separate `Domain`, `Application`, `Infrastructure`, `Persistence`, `Contracts`, and `Api` projects wired with MediatR + AutoMapper.
- **Override:** Kept the solution to **3 lean projects** (`RestockRadar.Domain`, `RestockRadar.Infrastructure`, `RestockRadar.Api`) with explicit C# mapping methods.
- **Why:** For a focused internal ops console, MediatR + AutoMapper add indirection and runtime reflection failures without solving a real problem. Explicit static/record projections are faster to read, refactor, and compile-check.

## Override 2: Required deterministic fallback for Review Theme Analysis
- **Default proposal:** Call an external LLM API directly on `GET /api/skus/{code}/reviews/summary`.
- **Override:** Introduced `IReviewThemeAnalyzer` with `DeterministicReviewThemeAnalyzer` as the default implementation and zero external API calls on hot `GET` paths.
- **Why:** Calling an LLM synchronously inside a dashboard `GET` introduces latency spikes, unpredictable cost, and demo failures when API keys are absent or rate-limited. The deterministic analyzer guarantees sub-5ms responses and repeatable tests while preserving a clean seam for async LLM enrichment.

## Override 3: Enforced explicit `DateOnly` sales windows instead of averaging only non-zero rows
- **Default proposal:** `sales.Average(s => s.UnitsSold)` over returned database rows.
- **Override:** Divide total units sold in `[asOfDate - (windowDays - 1), asOfDate]` by `windowDays` (counting missing days as zero sales).
- **Why:** Averaging only rows present in `daily_sales` silently inflates velocity for slow-moving SKUs that sell 2 days out of 14, causing over-ordering and bloated FBA storage fees. Caught and locked down via unit tests first.

## Override 4: Separate transactional Postgres state from flexible MongoDB snapshots
- **Default proposal:** Store everything in Postgres with `jsonb` columns, or store everything in MongoDB.
- **Override:** Kept inventory counts, daily sales ledger, and adjustments in PostgreSQL (strict relational integrity, composite `(sku_id, sale_date)` index, transactional updates) and marketplace snapshots/reviews in MongoDB (variable omnichannel schemas + native TTL expiry).
- **Why:** Demonstrates deliberate polyglot persistence driven by access patterns rather than tech-stack checkbox stuffing.
