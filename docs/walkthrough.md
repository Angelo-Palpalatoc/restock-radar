# Restock Radar walkthrough

This guide explains the portfolio demo from an operator's point of view, then connects each screen to the code behind it. The catalog and marketplace activity are synthetic HearthVane Home data.

## Open the demo

The public frontend is at <https://restock-radar-psi.vercel.app/>. Its deployed API is at <https://restock-radar-api-d9vv.onrender.com>; the API's `/health` endpoint reports readiness for PostgreSQL and MongoDB. The frontend needs the API and both databases to be available before it can show dashboard data. The status pill in the header displays that readiness. If the page loads but the dashboard shows an error, use **Refresh** and check the status pill; a successful page load alone does not prove the API is ready.

For local use, follow the commands in [README.md](../README.md#local-setup). The local frontend runs on `http://localhost:5173` and calls the API on `http://localhost:5080` by default. A deployed frontend uses the `VITE_API_BASE_URL` value supplied at build time.

## A five-minute tour

1. **Read the summary cards.** **SKUs at Risk** counts out-of-stock, critical, and warning products. **Recommended Reorder** totals suggested purchase units and their estimated cost. **Listing Regressions** counts alerts from changes between marketplace snapshots. **Negative Review Share** is the fraction of reviews rated three stars or below.
2. **Change the velocity window.** Select **7d**, **14d**, or **30d** in the header. The dashboard and any open SKU detail are recalculated from sales in that trailing window. Days with no recorded sales still count in the denominator, so a sporadic seller's velocity is not inflated.
3. **Find a SKU to investigate.** Search by SKU code, name, or category. Use the risk and channel filters, or sort the table by risk, on-hand units, velocity, days of cover, or reorder quantity. The table shows inbound units beneath on-hand stock and estimated line cost beneath a nonzero reorder quantity.
4. **Open the SKU row.** The detail drawer shows the forecast inputs, daily sales trend, listing alerts, adjustment audit log, marketplace snapshot history, complaint themes, and recent reviews. **Close** or Escape returns to the queue.
5. **Follow a signal.** Select a card in **Listing Health Regressions** to open its SKU. The **Review Complaint Radar** summarizes recurring themes in low-rated reviews, with example excerpts. The theme analyzer is deterministic; it does not call a live AI model.

## Understand the forecast

The domain calculator is [`RestockForecastCalculator`](../src/RestockRadar.Domain/Forecasting/RestockForecastCalculator.cs). Its key values are:

| Value | Calculation |
| --- | --- |
| Average daily sales | Units sold in the selected window / number of days in that window, including zero-sale days |
| Days of cover | On-hand units / unrounded average daily sales |
| Reorder point | Ceiling of average daily sales × (supplier lead time + safety stock days) |
| Recommended PO | Maximum of zero and (reorder point + ceiling of average daily sales × target cover days − on-hand − inbound units) |

For example, if a SKU sells 28 units over 14 days, has 12 on hand, 5 inbound, a 7-day lead time, 3 safety stock days, and a 20-day target cover, its velocity is 2 units/day, days of cover is 6, reorder point is 20, and recommended PO is 43 units. Because 6 days of cover is at or below the 7-day lead time, its risk is **Critical**.

The risk labels mean:

| Label | Rule |
| --- | --- |
| Out of Stock | On-hand units are zero |
| Critical | Days of cover are at or below lead time |
| Warning | Days of cover are above lead time but at or below lead time plus safety stock days |
| Healthy | Days of cover exceed lead time plus safety stock days |
| No Velocity | No sales in the window, but some stock is on hand; days of cover is undefined |

These are planning signals, not an automatically submitted purchase order. Changing the window can change the risk and suggested quantity.

## Understand listing and review signals

For each SKU and marketplace channel, the API compares the latest two listing snapshots. A rating drop of at least 0.2 stars creates a warning, and a drop of at least 0.5 creates a critical alert. A price move of at least 10% in either direction creates a warning. Losing Buy Box ownership creates a critical alert. See [`ListingSnapshotDiffer`](../src/RestockRadar.Domain/Listings/ListingSnapshotDiffer.cs).

The review radar groups reviews rated three stars or below into product complaint themes such as slipping, edge curling, odor, sizing, durability, and packaging. A theme's percentage is its share of negative reviews, not its share of all reviews. Snapshots and raw reviews live in MongoDB; SKU inventory, daily sales, and adjustment history live in PostgreSQL.

## Try an inventory adjustment locally

The public demo is read-only so that visitors cannot change its shared data. In a local Development run, open a SKU and use the inventory adjustment form in its drawer. Enter a positive whole number to add stock or a negative whole number to remove it, and supply a reason of at least three characters. The interface previews the resulting on-hand count. It rejects a zero delta or a change that would make stock negative.

**Apply Adjustment** writes a PostgreSQL audit record and updates the stock count inside a row-locked transaction. The API returns a recalculated SKU forecast; the dashboard updates and then retrieves the authoritative detail again. Local Development writes change its stored data, so use a clear reason when demonstrating it.

## How a request moves through the system

```mermaid
flowchart LR
  Browser[React dashboard] -->|GET dashboard / SKU; POST adjustment in Development| API[ASP.NET Core API]
  API --> Ops[OperationsService]
  Ops --> PG[(PostgreSQL: SKUs, sales, adjustments)]
  Ops --> Mongo[(MongoDB: snapshots, reviews)]
  Ops --> Domain[Forecast, snapshot diff, review theme logic]
```

The frontend's API calls are in [`web/src/api/client.ts`](../web/src/api/client.ts). API routes are in [`Program.cs`](../src/RestockRadar.Api/Program.cs). The operations service joins data by SKU code, and the pure domain classes perform the calculations. For deployment and data ownership details, see [Architecture & Operations](architecture.md).

## If something looks wrong

- **The page opens but dashboard data does not:** Check the header's health status and the API's `/health` endpoint. A sleeping or unhealthy API may need time to become ready; use **Refresh** after it does.
- **A SKU has no days-of-cover value:** It has no recorded sales in the selected window and still has stock on hand. Try a longer velocity window to see whether the classification changes.
- **An alert is missing:** Listing alerts require two snapshots for the same SKU and channel, with a change that crosses a threshold.
- **The numbers change after a local adjustment:** In Development, the on-hand count, days of cover, risk, and recommended PO are recalculated from the new stock level.

## Code reading order

Start with [`App.tsx`](../web/src/App.tsx) to see how the dashboard is loaded. Then read [`SkuTable.tsx`](../web/src/components/SkuTable.tsx) for filtering and sorting, [`SkuDetailDrawer.tsx`](../web/src/components/SkuDetailDrawer.tsx) for the operator workflow, the API routes in [`Program.cs`](../src/RestockRadar.Api/Program.cs), and finally the forecast and snapshot diff domain classes linked above.
