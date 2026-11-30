import type { DashboardSummaryDto } from '../types/api';
import { formatCurrency, formatPercent, formatUnits } from '../utils/format';

interface KpiStripProps {
  dashboard: DashboardSummaryDto;
}

export function KpiStrip({ dashboard }: KpiStripProps) {
  const criticalAlerts = dashboard.activeAlerts.filter(
    (a) => a.severity === 'Critical',
  ).length;
  const warningAlerts = dashboard.activeAlerts.length - criticalAlerts;

  const totalReviews = dashboard.reviewSummary.totalReviewsAnalyzed;
  const negativeReviews = dashboard.reviewSummary.negativeReviewsCount;
  const negativeShare = totalReviews > 0 ? negativeReviews / totalReviews : 0;

  return (
    <section className="kpi-strip" aria-label="Operations summary metrics">
      <article className="kpi-card">
        <span className="kpi-label">SKUs at Risk</span>
        <div className="kpi-value-row">
          <span
            className={`kpi-value tabular ${
              dashboard.outOfStockCount > 0 || dashboard.criticalCount > 0
                ? 'tone-critical'
                : dashboard.warningCount > 0
                  ? 'tone-warning'
                  : 'tone-healthy'
            }`}
          >
            {formatUnits(dashboard.skusAtRisk)}
          </span>
          <span className="kpi-unit tabular">of {formatUnits(dashboard.totalSkus)} SKUs</span>
        </div>
        <div className="kpi-meta tabular">
          <span className="kpi-breakdown-item critical">
            {dashboard.outOfStockCount} OOS
          </span>
          <span aria-hidden="true">·</span>
          <span className="kpi-breakdown-item critical">
            {dashboard.criticalCount} Critical
          </span>
          <span aria-hidden="true">·</span>
          <span className="kpi-breakdown-item warning">
            {dashboard.warningCount} Warning
          </span>
        </div>
      </article>

      <article className="kpi-card">
        <span className="kpi-label">Recommended Reorder</span>
        <div className="kpi-value-row">
          <span className="kpi-value tabular">
            {formatUnits(dashboard.totalRecommendedOrderUnits)}
          </span>
          <span className="kpi-unit">units</span>
        </div>
        <div className="kpi-meta tabular">
          <span>Est. PO cost {formatCurrency(dashboard.estimatedRestockCostUsd)}</span>
        </div>
      </article>

      <article className="kpi-card">
        <span className="kpi-label">Listing Regressions</span>
        <div className="kpi-value-row">
          <span
            className={`kpi-value tabular ${
              criticalAlerts > 0
                ? 'tone-critical'
                : warningAlerts > 0
                  ? 'tone-warning'
                  : 'tone-healthy'
            }`}
          >
            {formatUnits(dashboard.activeListingAlertsCount)}
          </span>
          <span className="kpi-unit">active alerts</span>
        </div>
        <div className="kpi-meta tabular">
          <span className={criticalAlerts > 0 ? 'kpi-breakdown-item critical' : ''}>
            {criticalAlerts} Critical
          </span>
          <span aria-hidden="true">·</span>
          <span className={warningAlerts > 0 ? 'kpi-breakdown-item warning' : ''}>
            {warningAlerts} Warning
          </span>
        </div>
      </article>

      <article className="kpi-card">
        <span className="kpi-label">Negative Review Share</span>
        <div className="kpi-value-row">
          <span
            className={`kpi-value tabular ${
              negativeShare >= 0.35
                ? 'tone-critical'
                : negativeShare >= 0.2
                  ? 'tone-warning'
                  : 'tone-healthy'
            }`}
          >
            {formatPercent(negativeShare)}
          </span>
          <span className="kpi-unit">≤ 3★ rating</span>
        </div>
        <div className="kpi-meta tabular">
          <span>
            {formatUnits(negativeReviews)} negative of {formatUnits(totalReviews)} reviews
          </span>
        </div>
      </article>
    </section>
  );
}
