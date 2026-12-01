import { useMemo, useState } from 'react';
import type { RestockRiskLevel, SkuOverviewDto } from '../types/api';
import {
  formatCurrency,
  formatDecimal,
  formatRiskLabel,
  formatUnits,
  formatWholeCurrency,
  isAtRisk,
  RISK_SORT_WEIGHT,
} from '../utils/format';
import { RiskBadge } from './RiskBadge';

export type RiskFilter = 'All' | 'AtRisk' | RestockRiskLevel;

type SortKey = 'risk' | 'onHand' | 'velocity' | 'daysOfCover' | 'reorderQty';
type SortDirection = 'asc' | 'desc';

const DEFAULT_SORT_DIRECTION: Record<SortKey, SortDirection> = {
  risk: 'desc',
  onHand: 'desc',
  velocity: 'desc',
  daysOfCover: 'asc',
  reorderQty: 'desc',
};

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
  const [sortKey, setSortKey] = useState<SortKey>('risk');
  const [sortDirection, setSortDirection] = useState<SortDirection>('desc');

  const handleSort = (key: SortKey) => {
    if (sortKey === key) {
      setSortDirection((prev) => (prev === 'asc' ? 'desc' : 'asc'));
    } else {
      setSortKey(key);
      setSortDirection(DEFAULT_SORT_DIRECTION[key]);
    }
  };

  const getAriaSort = (key: SortKey): 'ascending' | 'descending' | 'none' => {
    if (sortKey !== key) return 'none';
    return sortDirection === 'asc' ? 'ascending' : 'descending';
  };

  const getSortIndicator = (key: SortKey): string => {
    if (sortKey !== key) return '↕';
    return sortDirection === 'asc' ? '▲' : '▼';
  };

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

  const sortedSkus = useMemo(() => {
    const dir = sortDirection === 'asc' ? 1 : -1;

    return [...filteredSkus].sort((a, b) => {
      let diff = 0;

      switch (sortKey) {
        case 'risk': {
          diff = (RISK_SORT_WEIGHT[a.riskLevel] - RISK_SORT_WEIGHT[b.riskLevel]) * dir;
          if (diff === 0) {
            const aCover = a.daysOfCover ?? Number.POSITIVE_INFINITY;
            const bCover = b.daysOfCover ?? Number.POSITIVE_INFINITY;
            if (aCover !== bCover) return aCover - bCover;
          }
          break;
        }
        case 'onHand':
          diff = (a.onHandUnits - b.onHandUnits) * dir;
          break;
        case 'velocity':
          diff = (a.averageDailySales - b.averageDailySales) * dir;
          break;
        case 'daysOfCover': {
          if (a.daysOfCover === null && b.daysOfCover === null) {
            diff = 0;
          } else if (a.daysOfCover === null) {
            return 1;
          } else if (b.daysOfCover === null) {
            return -1;
          } else {
            diff = (a.daysOfCover - b.daysOfCover) * dir;
          }
          break;
        }
        case 'reorderQty':
          diff = (a.recommendedOrderUnits - b.recommendedOrderUnits) * dir;
          break;
      }

      if (diff !== 0) return diff;
      return a.skuCode.localeCompare(b.skuCode);
    });
  }, [filteredSkus, sortKey, sortDirection]);

  return (
    <section className="panel-card" aria-labelledby="sku-table-heading">
      <div className="panel-header">
        <div>
          <h2 id="sku-table-heading" className="panel-title">
            SKU Inventory &amp; Restock Queue
          </h2>
          <span className="panel-subtitle tabular">
            Showing {sortedSkus.length} of {skus.length} SKUs · {windowDays}d trailing velocity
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
        <div className="mobile-sort">
          <label htmlFor="mobile-sort-select">Sort by</label>
          <select
            id="mobile-sort-select"
            className="channel-select"
            value={sortKey}
            onChange={(e) => {
              const key = e.target.value as SortKey;
              setSortKey(key);
              setSortDirection(DEFAULT_SORT_DIRECTION[key]);
            }}
          >
            <option value="risk">Risk</option>
            <option value="daysOfCover">Days of cover</option>
            <option value="onHand">On hand</option>
            <option value="velocity">Velocity</option>
            <option value="reorderQty">Reorder quantity</option>
          </select>
          <button
            type="button"
            className="sort-direction-btn"
            aria-label={`Sort ${sortDirection === 'asc' ? 'descending' : 'ascending'}`}
            onClick={() => setSortDirection((current) => current === 'asc' ? 'desc' : 'asc')}
          >
            {sortDirection === 'asc' ? '↑' : '↓'}
          </button>
        </div>
      </div>

      <div className="table-scroll">
        <table className="data-table">
          <thead>
            <tr>
              <th scope="col">SKU / Product</th>
              <th scope="col">Channel</th>
              <th
                scope="col"
                className="align-right"
                aria-sort={getAriaSort('onHand')}
              >
                <button
                  type="button"
                  className={`sort-header-btn ${sortKey === 'onHand' ? 'is-active' : ''}`}
                  onClick={() => handleSort('onHand')}
                >
                  <span>On Hand</span>
                  <span className="sort-indicator" aria-hidden="true">
                    {getSortIndicator('onHand')}
                  </span>
                </button>
              </th>
              <th
                scope="col"
                className="align-right"
                aria-sort={getAriaSort('velocity')}
              >
                <button
                  type="button"
                  className={`sort-header-btn ${sortKey === 'velocity' ? 'is-active' : ''}`}
                  onClick={() => handleSort('velocity')}
                >
                  <span>Velocity (Avg/Day)</span>
                  <span className="sort-indicator" aria-hidden="true">
                    {getSortIndicator('velocity')}
                  </span>
                </button>
              </th>
              <th
                scope="col"
                className="align-right"
                aria-sort={getAriaSort('daysOfCover')}
              >
                <button
                  type="button"
                  className={`sort-header-btn ${sortKey === 'daysOfCover' ? 'is-active' : ''}`}
                  onClick={() => handleSort('daysOfCover')}
                >
                  <span>Days of Cover</span>
                  <span className="sort-indicator" aria-hidden="true">
                    {getSortIndicator('daysOfCover')}
                  </span>
                </button>
              </th>
              <th
                scope="col"
                className="align-right"
                aria-sort={getAriaSort('reorderQty')}
              >
                <button
                  type="button"
                  className={`sort-header-btn ${sortKey === 'reorderQty' ? 'is-active' : ''}`}
                  onClick={() => handleSort('reorderQty')}
                >
                  <span>Reorder Qty</span>
                  <span className="sort-indicator" aria-hidden="true">
                    {getSortIndicator('reorderQty')}
                  </span>
                </button>
              </th>
              <th scope="col">Listing</th>
              <th scope="col" aria-sort={getAriaSort('risk')}>
                <button
                  type="button"
                  className={`sort-header-btn ${sortKey === 'risk' ? 'is-active' : ''}`}
                  onClick={() => handleSort('risk')}
                >
                  <span>Risk</span>
                  <span className="sort-indicator" aria-hidden="true">
                    {getSortIndicator('risk')}
                  </span>
                </button>
              </th>
            </tr>
          </thead>
          <tbody>
            {sortedSkus.length === 0 ? (
              <tr>
                <td colSpan={8}>
                  <div className="state-box">
                    No SKUs match the active search and filter criteria.
                  </div>
                </td>
              </tr>
            ) : (
              sortedSkus.map((sku) => {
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
                    <td className="sku-identity-cell">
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

                    <td data-label="Channel">
                      <span className="channel-tag">{sku.primaryChannel}</span>
                    </td>

                    <td className="align-right tabular" data-label="On hand">
                      <strong>{formatUnits(sku.onHandUnits)}</strong>
                      {sku.inboundUnits > 0 && (
                        <span className="inbound-note">
                          +{formatUnits(sku.inboundUnits)} inbound
                        </span>
                      )}
                    </td>

                    <td className="align-right tabular" data-label="Velocity">
                      {formatDecimal(sku.averageDailySales)}
                      <span className="inbound-note">/day</span>
                    </td>

                    <td className="align-right tabular" data-label="Days of cover">
                      {sku.daysOfCover !== null
                        ? `${formatDecimal(sku.daysOfCover)}d`
                        : '—'}
                      <span className="inbound-note">
                        LT {sku.leadTimeDays}d
                      </span>
                    </td>

                    <td className="align-right tabular" data-label="Reorder qty">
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

                    <td data-label="Listing">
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

                    <td data-label="Risk">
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
