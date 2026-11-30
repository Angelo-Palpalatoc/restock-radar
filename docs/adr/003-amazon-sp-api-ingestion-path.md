# ADR 003: Synthetic Dataset in v1 & Future Amazon SP-API Path

- **Status:** Accepted
- **Date:** 2026-12-01

## Context
Scraping Amazon storefront pages violates Amazon's Terms of Service, and obtaining production Seller Central SP-API credentials requires an active seller account and restricted-role approval.

## Decision
- v1 ships with a deterministic, synthetic home-goods catalog (bath mats, kitchen liners, non-slip pads, pet bowls) seeded idempotently into Postgres and MongoDB. No third-party trademarks, logos, or scraped data are used.
- Snapshot and review persistence sits behind `IMarketplaceSnapshotStore`, allowing an Amazon SP-API (Catalog Items, Pricing, FBA Inventory, Orders) or Shopify webhook ingestion worker to plug in without changing domain logic or API contracts.

## Next Step for Production
Implement `AmazonSpApiSnapshotProvider` using LWA OAuth token refresh, exponential backoff on `429 QuotaExceeded`, and a scheduled `BackgroundService` / queue worker that writes snapshots to MongoDB and daily order rollups to Postgres.
