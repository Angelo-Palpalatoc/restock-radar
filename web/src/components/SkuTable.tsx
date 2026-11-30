import { useMemo } from 'react';
import type { RestockRiskLevel, SkuOverviewDto } from '../types/api';
import {
  formatCurrency,
  formatDecimal,
  formatRiskLabel,
  formatUnits,
  formatWholeCurrency,
  isAtRisk,
} from '../utils/format';
import { RiskBadge } from './RiskBadge';

export type RiskFilter = 'All' | 'AtRisk' | RestockRiskLevel;

const RISK_FILTERS: Array<{ value: RiskFilter; label: string }> = [
  { value: 'All', label: 'All' },
  { value: 'AtRisk', label: 'At Risk' },
  { value: 'OutOfStock', label: formatRiskLabel('OutOfStock') },
  { value: 'Critical', label: formatRiskLabel('Critical') },
  { value: 'Warning', label: formatRiskLabel('Warning') },
  { value: 'Healthy', label: formatRiskLabel('Healthy') },
  { value: 'NoVelocity', label: formatRiskLabel('NoVelocity') },
];

interface SkuTableProps {
  skus: SkuOverviewDto[];
  windowDays: number;
  searchQuery: string;
  onSearchChange: (value: string) => void;
  riskFilter: RiskFilter;
  onRiskFilterChange: (filter: RiskFilter) => void;
  channelFilter: string;
  onChannelFilterChange: (channel: string) => void;
  selectedSkuCode: string | null;
  onSelectSku: (skuCode: string) => void;
}

export function SkuTable({
  skus,
  windowDays,
  searchQuery,
  onSearchChange,
  riskFilter,
  onRiskFilterChange,
  channelFilter,
  onChannelFilterChange,
  selectedSkuCode,
  onSelectSku,
}: SkuTableProps) {
  const channels = useMemo(() => {
    const unique = new Set(skus.map((s) => s.primaryChannel));
    return Array.from(unique).sort((a, b) => a.localeCompare(b));
  }, [skus]);

  const filterCounts = useMemo(() => {
    const counts: Record<RiskFilter, number> = {
      All: skus.length,
      AtRisk: 0,
      OutOfStock: 0,
      Critical: 0,
      Warning: 0,
      Healthy: 0,
      NoVelocity: 0,
    };

    for (const sku of skus) {
      counts[sku.riskLevel] += 1;
      if (isAtRisk(sku.riskLevel)) {
        counts.AtRisk += 1;
      }
    }

    return counts;
  }, [skus]);

  const filteredSkus = useMemo(() => {
    const query = searchQuery.trim().toLowerCase();

    return skus.filter((sku) => {
      if (riskFilter === 'AtRisk' && !isAtRisk(sku.riskLevel)) {
        return false;
      }
      if (
        riskFilter !== 'All' &&
        riskFilter !== 'AtRisk' &&
        sku.riskLevel !== riskFilter
      ) {
        return false;
      }
      if (channelFilter !== 'ALL' && sku.primaryChannel !== channelFilter) {
        return false;
      }
      if (query.length > 0) {
        const matchesCode = sku.skuCode.toLowerCase().includes(query);
        const matchesName = sku.name.toLowerCase().includes(query);
        const matchesCategory = sku.category.toLowerCase().includes(query);
        if (!matchesCode && !matchesName && !matchesCategory) {
          return false;
        }
      }
      return true;
    });
  }, [skus, searchQuery, riskFilter, channelFilter]);

  return (
    <section className="panel-card" aria-labelledby="sku-table-heading">
      <div className="panel-header">
        <div>
          <h2 id="sku-table-heading" className="panel-title">
            SKU Inventory &amp; Restock Queue
          </h2>
          <span className="panel-subtitle tabular">
            Showing {filteredSkus.length} of {skus.length} SKUs · {windowDays}d trailing velocity
          </span>
        </div>
      </div>

      <div className="table-toolbar">
        <div className="toolbar-top">
          <div className="search-input-wrap">
            <label htmlFor="sku-search" className="sr-only">
              Search SKUs by code or product name
            </label>
            <input
              id="sku-search"
              type="search"
              className="search-input"
              placeholder="Search SKU code, product name, or category…"
              value={searchQuery}
              onChange={(e) => onSearchChange(e.target.value)}
            />
          </div>

          <div>
            <label htmlFor="channel-filter" className="sr-only">
              Filter by channel
            </label>
            <select
              id="channel-filter"
              className="channel-select"
              value={channelFilter}
              onChange={(e) => onChannelFilterChange(e.target.value)}
            >
              <option value="ALL">All channels</option>
              {channels.map((channel) => (
                <option key={channel} value={channel}>
                  {channel}
                </option>
              ))}
            </select>
          </div>
        </div>

        <div className="filter-pills" role="group" aria-label="Filter SKUs by risk status">
          {RISK_FILTERS.map((item) => (
            <button
              key={item.value}
              type="button"
              className="filter-pill"
              aria-pressed={riskFilter === item.value}
              onClick={() => onRiskFilterChange(item.value)}
            >
              <span>{item.label}</span>
              <span className="filter-pill-count tabular">
                {filterCounts[item.value]}
              </span>
            </button>
          ))}
        </div>
      </div>

      <div className="table-scroll">
        <table className="data-table">
          <thead>
            <tr>
              <th scope="col">SKU / Product</th>
              <th scope="col">Channel</th>
              <th scope="col" className="align-right">
                On Hand
              </th>
              <th scope="col" className="align-right">
                Avg Daily Sales
              </th>
              <th scope="col" className="align-right">
                Days of Cover
              </th>
              <th scope="col" className="align-right">
                Reorder Qty
              </th>
              <th scope="col">Listing</th>
              <th scope="col">Risk</th>
            </tr>
          </thead>
          <tbody>
            {filteredSkus.length === 0 ? (
              <tr>
                <td colSpan={8}>
                  <div className="state-box">
                    No SKUs match the active search and filter criteria.
                  </div>
                </td>
              </tr>
            ) : (
              filteredSkus.map((sku) => {
                const isSelected = selectedSkuCode === sku.skuCode;
                const estLineCost = sku.recommendedOrderUnits * sku.unitCostUsd;
                return (
                  <tr
                    key={sku.skuCode}
                    className={`sku-row ${isSelected ? 'is-selected' : ''}`}
                    tabIndex={0}
                    aria-label={`Inspect ${sku.skuCode} ${sku.name}`}
                    onClick={() => onSelectSku(sku.skuCode)}
                    onKeyDown={(e) => {
                      if (e.key === 'Enter' || e.key === ' ') {
                        e.preventDefault();
                        onSelectSku(sku.skuCode);
                      }
                    }}
                  >
                    <td>
                      <div className="sku-cell-code mono">
                        <span>{sku.skuCode}</span>
                        {sku.activeAlertsCount > 0 && (
                          <span
                            className="sku-alert-dot"
                            title={`${sku.activeAlertsCount} active listing alert(s)`}
                          />
                        )}
                      </div>
                      <div className="sku-cell-name">{sku.name}</div>
                      <div className="sku-cell-cat">{sku.category}</div>
                    </td>

                    <td>
                      <span className="channel-tag">{sku.primaryChannel}</span>
                    </td>

                    <td className="align-right tabular">
                      <strong>{formatUnits(sku.onHandUnits)}</strong>
                      {sku.inboundUnits > 0 && (
                        <span className="inbound-note">
                          +{formatUnits(sku.inboundUnits)} inbound
                        </span>
                      )}
                    </td>

                    <td className="align-right tabular">
                      {formatDecimal(sku.averageDailySales)}
                      <span className="inbound-note">/day</span>
                    </td>

                    <td className="align-right tabular">
                      {sku.daysOfCover !== null
                        ? `${formatDecimal(sku.daysOfCover)}d`
                        : '—'}
                      <span className="inbound-note">
                        LT {sku.leadTimeDays}d
                      </span>
                    </td>

                    <td className="align-right tabular">
                      {sku.recommendedOrderUnits > 0 ? (
                        <>
                          <span className="reorder-qty-strong">
                            {formatUnits(sku.recommendedOrderUnits)}
                          </span>
                          <span className="inbound-note">
                            {formatWholeCurrency(estLineCost)}
                          </span>
                        </>
                      ) : (
                        <span className="reorder-qty-zero">0</span>
                      )}
                    </td>

                    <td>
                      {sku.latestPriceUsd !== null || sku.latestRating !== null ? (
                        <div className="listing-cell tabular">
                          <div className="listing-price-rating">
                            <span>{formatCurrency(sku.latestPriceUsd)}</span>
                            {sku.latestRating !== null && (
                              <span>{formatDecimal(sku.latestRating)}★</span>
                            )}
                          </div>
                          {sku.buyBoxOwned !== null && (
                            <span
                              className={`buybox-tag ${
                                sku.buyBoxOwned ? 'owned' : 'lost'
                              }`}
                            >
                              {sku.buyBoxOwned ? 'Buy Box Owned' : 'Buy Box Lost'}
                            </span>
                          )}
                        </div>
                      ) : (
                        <span className="panel-subtitle">No snapshot</span>
                      )}
                    </td>

                    <td>
                      <RiskBadge level={sku.riskLevel} />
                    </td>
                  </tr>
                );
              })
            )}
          </tbody>
        </table>
      </div>
    </section>
  );
}
