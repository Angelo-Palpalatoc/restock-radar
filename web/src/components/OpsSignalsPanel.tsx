import type { ListingRegressionAlert, ReviewThemeSummary } from '../types/api';
import {
  formatAlertTypeLabel,
  formatDateTimeUtc,
  formatPercent,
} from '../utils/format';
import { SeverityBadge } from './RiskBadge';

interface OpsSignalsPanelProps {
  alerts: ListingRegressionAlert[];
  reviewSummary: ReviewThemeSummary;
  onSelectSku: (skuCode: string) => void;
}

export function OpsSignalsPanel({
  alerts,
  reviewSummary,
  onSelectSku,
}: OpsSignalsPanelProps) {
  return (
    <aside className="signals-rail" aria-label="Marketplace and review signals">
      <section className="panel-card" aria-labelledby="regressions-heading">
        <div className="panel-header">
          <div>
            <h2 id="regressions-heading" className="panel-title">
              Listing Health Regressions
            </h2>
            <span className="panel-subtitle tabular">
              {alerts.length} active snapshot diff{alerts.length === 1 ? '' : 's'}
            </span>
          </div>
        </div>

        {alerts.length === 0 ? (
          <div className="state-box">
            No active listing regressions detected across latest channel snapshots.
          </div>
        ) : (
          <ul className="alert-list">
            {alerts.map((alert, idx) => (
              <li
                key={`${alert.skuCode}-${alert.channel}-${alert.alertType}-${idx}`}
                className="alert-item"
              >
                <button
                  type="button"
                  className="alert-item-btn"
                  onClick={() => onSelectSku(alert.skuCode)}
                >
                  <div className="alert-item-top">
                    <span className="alert-item-sku">
                      <span className="mono">{alert.skuCode}</span>
                      <span className="channel-tag">{alert.channel}</span>
                    </span>
                    <SeverityBadge severity={alert.severity} />
                  </div>
                  <div className="alert-item-message">{alert.message}</div>
                  <div className="alert-item-meta tabular">
                    <span>{formatAlertTypeLabel(alert.alertType)}</span>
                    <span>{formatDateTimeUtc(alert.detectedAtUtc)}</span>
                  </div>
                </button>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section className="panel-card" aria-labelledby="review-radar-heading">
        <div className="panel-header">
          <div>
            <h2 id="review-radar-heading" className="panel-title">
              Review Complaint Radar
            </h2>
            <span className="panel-subtitle tabular">
              {reviewSummary.negativeReviewsCount} negative of{' '}
              {reviewSummary.totalReviewsAnalyzed} reviews
            </span>
          </div>
          <span className="mode-badge" title="Review theme analyzer mode">
            {reviewSummary.analyzerMode}
          </span>
        </div>

        {reviewSummary.themes.length === 0 ? (
          <div className="state-box">
            No negative review complaint themes detected.
          </div>
        ) : (
          <div className="theme-list">
            {reviewSummary.themes.map((cluster) => {
              const pct = Math.max(
                0,
                Math.min(100, Math.round(cluster.shareOfNegativeReviews * 100)),
              );
              return (
                <div key={cluster.theme} className="theme-row">
                  <div className="theme-row-top">
                    <span className="theme-name">{cluster.theme}</span>
                    <span className="theme-stats tabular">
                      {cluster.mentionCount}{' '}
                      {cluster.mentionCount === 1 ? 'mention' : 'mentions'} ·{' '}
                      {formatPercent(cluster.shareOfNegativeReviews)}
                    </span>
                  </div>
                  <div
                    className="theme-bar-track"
                    role="progressbar"
                    aria-valuenow={pct}
                    aria-valuemin={0}
                    aria-valuemax={100}
                    aria-label={`${cluster.theme}: ${pct}% of negative reviews`}
                  >
                    <div
                      className="theme-bar-fill"
                      style={{ width: `${pct}%` }}
                    />
                  </div>
                  {cluster.sampleExcerpts.length > 0 && (
                    <ul className="theme-excerpts">
                      {cluster.sampleExcerpts.slice(0, 2).map((excerpt, i) => (
                        <li key={i} className="theme-excerpt">
                          “{excerpt}”
                        </li>
                      ))}
                    </ul>
                  )}
                </div>
              );
            })}
          </div>
        )}
      </section>
    </aside>
  );
}
