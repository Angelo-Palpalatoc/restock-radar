# AI-DLC Inception — Business Intent

## Context
High-volume Amazon U.S. private-label brands expanding into omnichannel retail manage hundreds of everyday home-goods SKUs (kitchen mats, bath rugs, drawer liners, pet bowls) across multiple warehouses and sales channels.

Two silent operational failures erode margin daily:
1. **Unplanned stockouts:** Running out of a top-selling SKU costs immediate revenue, drops Best Sellers Rank (BSR), and forfeits Buy Box momentum that takes weeks of ad spend to recover.
2. **Listing & review regressions:** A bad manufacturing batch (e.g., backing peeling or edges curling) shows up in 1–2 star reviews days before return-rate reports flag it, while sudden price or Buy Box changes slip past manual checks.

## Objective
Build **Restock Radar**, a focused internal operations console that gives supply-chain and brand managers one morning view to:
- Quantify **days of cover** and **reorder urgency** per SKU using trailing sales velocity, supplier lead time, and safety stock.
- Detect **listing health regressions** (rating drop, price shift, stockout risk) by diffing versioned marketplace snapshots.
- Surface **recurring customer complaint themes** from incoming reviews without requiring manual spreadsheet tagging.

## Non-Goals (v1)
- No live Amazon SP-API credentials or marketplace scraping (synthetic home-goods dataset modeled on realistic seller metrics; SP-API adapter boundary documented in [ADR 003](../../docs/adr/003-amazon-sp-api-ingestion-path.md)).
- No multi-tenant SaaS billing, RBAC matrix, or microservices split.
