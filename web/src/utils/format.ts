import type {
  DashboardSummaryDto,
  ListingAlertType,
  RestockRiskLevel,
  SkuOverviewDto,
} from '../types/api';

const currencyFormatter = new Intl.NumberFormat('en-US', {
  style: 'currency',
  currency: 'USD',
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

const compactCurrencyFormatter = new Intl.NumberFormat('en-US', {
  style: 'currency',
  currency: 'USD',
  minimumFractionDigits: 0,
  maximumFractionDigits: 0,
});

const integerFormatter = new Intl.NumberFormat('en-US', {
  maximumFractionDigits: 0,
});

const decimalFormatter = new Intl.NumberFormat('en-US', {
  minimumFractionDigits: 1,
  maximumFractionDigits: 1,
});

export function formatCurrency(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—';
  return currencyFormatter.format(value);
}

export function formatWholeCurrency(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—';
  return compactCurrencyFormatter.format(value);
}

export function formatUnits(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—';
  return integerFormatter.format(value);
}

export function formatDecimal(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—';
  return decimalFormatter.format(value);
}

export function formatPercent(ratio: number): string {
  const clamped = Math.max(0, Math.min(1, ratio));
  return `${Math.round(clamped * 100)}%`;
}

export function formatShortDate(isoOrDateOnly: string): string {
  const parsed = isoOrDateOnly.length === 10
    ? new Date(`${isoOrDateOnly}T00:00:00Z`)
    : new Date(isoOrDateOnly);

  if (Number.isNaN(parsed.getTime())) return isoOrDateOnly;

  return parsed.toLocaleDateString('en-US', {
    month: 'short',
    day: 'numeric',
    timeZone: 'UTC',
  });
}

export function formatDateTimeUtc(iso: string): string {
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) return iso;

  return `${parsed.toLocaleDateString('en-US', {
    month: 'short',
    day: 'numeric',
    timeZone: 'UTC',
  })}, ${parsed.toLocaleTimeString('en-US', {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
    timeZone: 'UTC',
  })} UTC`;
}

export function formatRiskLabel(level: RestockRiskLevel): string {
  switch (level) {
    case 'OutOfStock':
      return 'Out of Stock';
    case 'Critical':
      return 'Critical';
    case 'Warning':
      return 'Warning';
    case 'Healthy':
      return 'Healthy';
    case 'NoVelocity':
      return 'No Velocity';
  }
}

export function formatAlertTypeLabel(type: ListingAlertType): string {
  switch (type) {
    case 'BuyBoxLost':
      return 'Buy Box Lost';
    case 'RatingDrop':
      return 'Rating Drop';
    case 'PriceShift':
      return 'Price Shift';
  }
}

export function isAtRisk(level: RestockRiskLevel): boolean {
  return level === 'OutOfStock' || level === 'Critical' || level === 'Warning';
}

export const RISK_SORT_WEIGHT: Record<RestockRiskLevel, number> = {
  OutOfStock: 4,
  Critical: 3,
  Warning: 2,
  Healthy: 1,
  NoVelocity: 0,
};

export function patchDashboardWithSku(
  dashboard: DashboardSummaryDto,
  updatedSku: SkuOverviewDto,
): DashboardSummaryDto {
  const nextSkus = dashboard.skus
    .map((sku) => (sku.skuCode === updatedSku.skuCode ? updatedSku : sku))
    .sort((a, b) => {
      const riskDiff = RISK_SORT_WEIGHT[b.riskLevel] - RISK_SORT_WEIGHT[a.riskLevel];
      if (riskDiff !== 0) return riskDiff;
      const aCover = a.daysOfCover ?? Number.POSITIVE_INFINITY;
      const bCover = b.daysOfCover ?? Number.POSITIVE_INFINITY;
      if (aCover !== bCover) return aCover - bCover;
      return a.skuCode.localeCompare(b.skuCode);
    });

  const outOfStockCount = nextSkus.filter((s) => s.riskLevel === 'OutOfStock').length;
  const criticalCount = nextSkus.filter((s) => s.riskLevel === 'Critical').length;
  const warningCount = nextSkus.filter((s) => s.riskLevel === 'Warning').length;
  const totalRecommendedOrderUnits = nextSkus.reduce(
    (sum, s) => sum + s.recommendedOrderUnits,
    0,
  );
  const estimatedRestockCostUsd =
    Math.round(
      nextSkus.reduce((sum, s) => sum + s.recommendedOrderUnits * s.unitCostUsd, 0) * 100,
    ) / 100;

  return {
    ...dashboard,
    totalSkus: nextSkus.length,
    skusAtRisk: outOfStockCount + criticalCount + warningCount,
    outOfStockCount,
    criticalCount,
    warningCount,
    totalRecommendedOrderUnits,
    estimatedRestockCostUsd,
    skus: nextSkus,
  };
}
