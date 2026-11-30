import { useEffect, useRef, useState } from 'react';
import { adjustSkuInventory, ApiError } from '../api/client';
import type { SkuDetailDto, SkuOverviewDto } from '../types/api';
import {
  formatAlertTypeLabel,
  formatCurrency,
  formatDateTimeUtc,
  formatDecimal,
  formatPercent,
  formatUnits,
} from '../utils/format';
import { RiskBadge, SeverityBadge } from './RiskBadge';
import { SparklineChart } from './SparklineChart';

const QUICK_DELTAS = [-10, -5, 25, 50];

interface SkuDetailDrawerProps {
  skuCode: string;
  windowDays: number;
  detail: SkuDetailDto | null;
  isLoading: boolean;
  error: string | null;
  onRetry: () => void;
  onClose: () => void;
  onInventoryAdjusted: (
    updatedOverview: SkuOverviewDto,
    appliedDelta: number,
    appliedReason: string,
  ) => Promise<void>;
}

export function SkuDetailDrawer({
  skuCode,
  windowDays,
  detail,
  isLoading,
  error,
  onRetry,
  onClose,
  onInventoryAdjusted,
}: SkuDetailDrawerProps) {
  const closeButtonRef = useRef<HTMLButtonElement>(null);

  const [deltaInput, setDeltaInput] = useState<string>('');
  const [reasonInput, setReasonInput] = useState<string>('');
  const [formError, setFormError] = useState<string | null>(null);
  const [formSuccess, setFormSuccess] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  // Reset form state when switching SKU
  useEffect(() => {
    setDeltaInput('');
    setReasonInput('');
    setFormError(null);
    setFormSuccess(null);
  }, [skuCode]);

  // Focus close button only when opening or switching SKU
  useEffect(() => {
    closeButtonRef.current?.focus();
  }, [skuCode]);

  // Close on Escape key
  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault();
        onClose();
      }
    };

    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [onClose]);

  const parsedDelta = Number.parseInt(deltaInput, 10);
  const hasValidInteger =
    deltaInput.trim() !== '' &&
    /^-?\d+$/.test(deltaInput.trim()) &&
    !Number.isNaN(parsedDelta);

  const overview = detail?.overview ?? null;
  const projectedOnHand =
    overview && hasValidInteger ? overview.onHandUnits + parsedDelta : null;

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setFormError(null);
    setFormSuccess(null);

    if (!overview) return;

    if (!hasValidInteger || parsedDelta === 0) {
      setFormError('Enter a non-zero whole number of units (e.g. 50 or -10).');
      return;
    }

    if (overview.onHandUnits + parsedDelta < 0) {
      setFormError(
        `Adjustment of ${parsedDelta} would result in negative inventory (current on-hand: ${overview.onHandUnits}).`,
      );
      return;
    }

    const trimmedReason = reasonInput.trim();
    if (trimmedReason.length < 3) {
      setFormError('Provide an adjustment reason of at least 3 characters.');
      return;
    }

    setIsSubmitting(true);
    try {
      const updated = await adjustSkuInventory(overview.skuCode, {
        deltaUnits: parsedDelta,
        reason: trimmedReason,
        windowDays,
      });

      await onInventoryAdjusted(updated, parsedDelta, trimmedReason);
      setDeltaInput('');
      setReasonInput('');
      setFormSuccess(
        `Inventory updated (${parsedDelta > 0 ? `+${parsedDelta}` : parsedDelta} units → ${formatUnits(updated.onHandUnits)} on hand).`,
      );
    } catch (err) {
      if (err instanceof ApiError) {
        setFormError(err.message);
      } else if (err instanceof Error) {
        setFormError(err.message);
      } else {
        setFormError('Failed to record inventory adjustment.');
      }
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <div
      className="drawer-backdrop"
      role="presentation"
      onClick={(e) => {
        if (e.target === e.currentTarget) onClose();
      }}
    >
      <div
        className="drawer-panel"
        role="dialog"
        aria-modal="true"
        aria-labelledby="drawer-sku-title"
      >
        <div className="drawer-header">
          <div>
            <div className="drawer-title-row">
              <span className="mono" style={{ fontWeight: 700, fontSize: 13 }}>
                {skuCode}
              </span>
              {overview && (
                <>
                  <span className="channel-tag">{overview.primaryChannel}</span>
                  <RiskBadge level={overview.riskLevel} />
                </>
              )}
            </div>
            <h2 id="drawer-sku-title" className="drawer-title">
              {overview ? overview.name : `Loading ${skuCode}…`}
            </h2>
            {overview && (
              <p className="drawer-subtitle">
                {overview.category} · Unit cost {formatCurrency(overview.unitCostUsd)} · Lead{' '}
                {overview.leadTimeDays}d / Safety {overview.safetyStockDays}d / Target{' '}
                {overview.targetCoverDays}d
              </p>
            )}
          </div>

          <button
            ref={closeButtonRef}
            type="button"
            className="btn-secondary"
            onClick={onClose}
            aria-label="Close SKU detail drawer"
          >
            Close
          </button>
        </div>

        <div className="drawer-body">
          {isLoading && !detail && (
            <div className="state-box">Loading SKU telemetry, sales trend, and snapshots…</div>
          )}

          {error && (
            <div className="error-banner" role="alert">
              <div>
                <p className="error-banner-title">Could not load SKU details</p>
                <p className="error-banner-detail">{error}</p>
              </div>
              <button type="button" className="btn-secondary" onClick={onRetry}>
                Retry
              </button>
            </div>
          )}

          {detail && overview && (
            <>
              <section className="drawer-section" aria-label="SKU forecast metrics">
                <h3 className="drawer-section-title">
                  <span>Inventory &amp; Forecast ({windowDays}d window)</span>
                </h3>
                <div className="metrics-grid tabular">
                  <div className="metric-tile">
                    <div className="metric-tile-label">On Hand</div>
                    <div className="metric-tile-value">
                      {formatUnits(overview.onHandUnits)}
                    </div>
                  </div>
                  <div className="metric-tile">
                    <div className="metric-tile-label">Inbound</div>
                    <div className="metric-tile-value">
                      {formatUnits(overview.inboundUnits)}
                    </div>
                  </div>
                  <div className="metric-tile">
                    <div className="metric-tile-label">Avg Daily Sales</div>
                    <div className="metric-tile-value">
                      {formatDecimal(overview.averageDailySales)}/d
                    </div>
                  </div>
                  <div className="metric-tile">
                    <div className="metric-tile-label">Days of Cover</div>
                    <div className="metric-tile-value">
                      {overview.daysOfCover !== null
                        ? `${formatDecimal(overview.daysOfCover)}d`
                        : '—'}
                    </div>
                  </div>
                  <div className="metric-tile">
                    <div className="metric-tile-label">Reorder Point</div>
                    <div className="metric-tile-value">
                      {formatUnits(overview.reorderPointUnits)}
                    </div>
                  </div>
                  <div className="metric-tile">
                    <div className="metric-tile-label">Recommended PO</div>
                    <div className="metric-tile-value">
                      {formatUnits(overview.recommendedOrderUnits)}
                    </div>
                  </div>
                  <div className="metric-tile">
                    <div className="metric-tile-label">Latest Price</div>
                    <div className="metric-tile-value">
                      {formatCurrency(overview.latestPriceUsd)}
                    </div>
                  </div>
                  <div className="metric-tile">
                    <div className="metric-tile-label">Rating / Buy Box</div>
                    <div className="metric-tile-value">
                      {overview.latestRating !== null
                        ? `${formatDecimal(overview.latestRating)}★`
                        : '—'}{' '}
                      {overview.buyBoxOwned !== null && (
                        <span
                          className={`buybox-tag ${
                            overview.buyBoxOwned ? 'owned' : 'lost'
                          }`}
                        >
                          {overview.buyBoxOwned ? 'BB' : 'Lost'}
                        </span>
                      )}
                    </div>
                  </div>
                </div>
              </section>

              <section
                className="drawer-section"
                aria-label={
                  detail.dailySales.length > 0
                    ? `${detail.dailySales.length}-day daily sales trend`
                    : 'Daily sales trend'
                }
              >
                <h3 className="drawer-section-title">
                  <span>Daily Sales Trend</span>
                </h3>
                <SparklineChart points={detail.dailySales} />
              </section>

              <section className="drawer-section" aria-labelledby="adjust-inventory-heading">
                <h3 id="adjust-inventory-heading" className="drawer-section-title">
                  <span>Record Inventory Adjustment</span>
                </h3>
                {import.meta.env.PROD ? (
                  <p className="panel-subtitle" role="status">
                    This public demo is read-only. Run the app locally to try inventory adjustments.
                  </p>
                ) : (
                <form className="adjust-form" onSubmit={handleSubmit} noValidate>
                  <div className="quick-deltas" role="group" aria-label="Quick unit presets">
                    <span className="panel-subtitle">Quick delta:</span>
                    {QUICK_DELTAS.map((preset) => (
                      <button
                        key={preset}
                        type="button"
                        className="quick-delta-btn tabular"
                        onClick={() => {
                          setDeltaInput(String(preset));
                          setFormError(null);
                        }}
                      >
                        {preset > 0 ? `+${preset}` : preset}
                      </button>
                    ))}
                  </div>

                  <div className="adjust-form-row">
                    <div className="form-field">
                      <label htmlFor="adjust-delta" className="form-label">
                        Delta Units
                      </label>
                      <input
                        id="adjust-delta"
                        name="deltaUnits"
                        type="number"
                        step={1}
                        className="form-input tabular"
                        placeholder="e.g. 50 or -10"
                        value={deltaInput}
                        onChange={(e) => setDeltaInput(e.target.value)}
                        required
                      />
                    </div>

                    <div className="form-field">
                      <label htmlFor="adjust-reason" className="form-label">
                        Audit Reason
                      </label>
                      <input
                        id="adjust-reason"
                        name="reason"
                        type="text"
                        className="form-input"
                        placeholder="e.g. Received FBA replenishment shipment"
                        maxLength={200}
                        value={reasonInput}
                        onChange={(e) => setReasonInput(e.target.value)}
                        required
                      />
                    </div>
                  </div>

                  {formError && (
                    <div className="form-feedback error" role="alert">
                      {formError}
                    </div>
                  )}

                  {formSuccess && (
                    <div className="form-feedback success" role="status">
                      {formSuccess}
                    </div>
                  )}

                  <div className="adjust-footer">
                    <span className="projected-note tabular">
                      {projectedOnHand !== null ? (
                        <>
                          On-hand: {formatUnits(overview.onHandUnits)} →{' '}
                          <strong>{formatUnits(projectedOnHand)}</strong>
                        </>
                      ) : (
                        <>Current on-hand: {formatUnits(overview.onHandUnits)} units</>
                      )}
                    </span>

                    <button
                      type="submit"
                      className="btn-primary"
                      disabled={isSubmitting}
                    >
                      {isSubmitting ? 'Applying…' : 'Apply Adjustment'}
                    </button>
                  </div>
                </form>
                )}
              </section>

              {detail.activeAlerts.length > 0 && (
                <section className="drawer-section" aria-label="SKU listing alerts">
                  <h3 className="drawer-section-title">
                    <span>Active Listing Alerts ({detail.activeAlerts.length})</span>
                  </h3>
                  <div className="review-card-list">
                    {detail.activeAlerts.map((alert, idx) => (
                      <div key={idx} className="review-card">
                        <div className="review-card-top">
                          <span>
                            <strong>{formatAlertTypeLabel(alert.alertType)}</strong> ·{' '}
                            {alert.channel}
                          </span>
                          <SeverityBadge severity={alert.severity} />
                        </div>
                        <div className="review-card-title">{alert.message}</div>
                        <div className="panel-subtitle tabular" style={{ marginTop: 2 }}>
                          {formatDateTimeUtc(alert.detectedAtUtc)}
                        </div>
                      </div>
                    ))}
                  </div>
                </section>
              )}

              <section className="drawer-section" aria-label="Inventory adjustment audit log">
                <h3 className="drawer-section-title">
                  <span>Recent Adjustment Audit Log</span>
                  <span className="tabular">{detail.adjustments.length}</span>
                </h3>
                {detail.adjustments.length === 0 ? (
                  <p className="panel-subtitle" style={{ margin: 0 }}>
                    No inventory adjustments recorded yet.
                  </p>
                ) : (
                  <table className="compact-table tabular">
                    <thead>
                      <tr>
                        <th scope="col">Delta</th>
                        <th scope="col">On Hand</th>
                        <th scope="col">Reason</th>
                        <th scope="col" className="align-right">
                          Timestamp
                        </th>
                      </tr>
                    </thead>
                    <tbody>
                      {detail.adjustments.map((adj) => (
                        <tr key={adj.id}>
                          <td className={adj.deltaUnits > 0 ? 'delta-pos' : 'delta-neg'}>
                            {adj.deltaUnits > 0 ? `+${adj.deltaUnits}` : adj.deltaUnits}
                          </td>
                          <td>
                            {formatUnits(adj.previousOnHand)} → {formatUnits(adj.newOnHand)}
                          </td>
                          <td>{adj.reason}</td>
                          <td className="align-right">{formatDateTimeUtc(adj.createdAtUtc)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </section>

              <section className="drawer-section" aria-label="Marketplace snapshot history">
                <h3 className="drawer-section-title">
                  <span>Marketplace Snapshot History</span>
                  <span className="tabular">{detail.snapshots.length}</span>
                </h3>
                {detail.snapshots.length === 0 ? (
                  <p className="panel-subtitle" style={{ margin: 0 }}>
                    No listing snapshots captured for this SKU.
                  </p>
                ) : (
                  <div className="table-scroll">
                    <table className="compact-table tabular">
                      <thead>
                        <tr>
                          <th scope="col">Captured</th>
                          <th scope="col">Channel</th>
                          <th scope="col" className="align-right">
                            Price
                          </th>
                          <th scope="col" className="align-right">
                            Rating
                          </th>
                          <th scope="col">Buy Box</th>
                          <th scope="col" className="align-right">
                            BSR
                          </th>
                        </tr>
                      </thead>
                      <tbody>
                        {detail.snapshots.map((snap, idx) => (
                          <tr key={`${snap.capturedAtUtc}-${snap.channel}-${idx}`}>
                            <td>{formatDateTimeUtc(snap.capturedAtUtc)}</td>
                            <td>{snap.channel}</td>
                            <td className="align-right">{formatCurrency(snap.priceUsd)}</td>
                            <td className="align-right">
                              {formatDecimal(snap.rating)}★ ({formatUnits(snap.reviewCount)})
                            </td>
                            <td>
                              <span
                                className={`buybox-tag ${
                                  snap.buyBoxOwned ? 'owned' : 'lost'
                                }`}
                              >
                                {snap.buyBoxOwned ? 'Owned' : 'Lost'}
                              </span>
                            </td>
                            <td className="align-right">
                              {snap.bsrRank !== null ? `#${formatUnits(snap.bsrRank)}` : '—'}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </section>

              <section className="drawer-section" aria-label="SKU review complaint themes">
                <h3 className="drawer-section-title">
                  <span>SKU Review Themes &amp; Recent Feedback</span>
                  <span className="mode-badge">{detail.reviewSummary.analyzerMode}</span>
                </h3>

                {detail.reviewSummary.themes.length > 0 && (
                  <div className="theme-list" style={{ padding: 0 }}>
                    {detail.reviewSummary.themes.map((theme) => (
                      <div key={theme.theme} className="theme-row">
                        <div className="theme-row-top">
                          <span className="theme-name">{theme.theme}</span>
                          <span className="theme-stats tabular">
                            {theme.mentionCount} ·{' '}
                            {formatPercent(theme.shareOfNegativeReviews)}
                          </span>
                        </div>
                        <div className="theme-bar-track">
                          <div
                            className="theme-bar-fill"
                            style={{
                              width: `${Math.round(theme.shareOfNegativeReviews * 100)}%`,
                            }}
                          />
                        </div>
                      </div>
                    ))}
                  </div>
                )}

                {detail.recentReviews.length === 0 ? (
                  <p className="panel-subtitle" style={{ margin: 0 }}>
                    No recent customer reviews found for this SKU.
                  </p>
                ) : (
                  <div className="review-card-list">
                    {detail.recentReviews.map((review, idx) => (
                      <article
                        key={`${review.reviewedAtUtc}-${idx}`}
                        className="review-card"
                      >
                        <div className="review-card-top tabular">
                          <span
                            className={`review-rating-pill ${
                              review.rating <= 3 ? 'is-negative' : ''
                            }`}
                          >
                            {review.rating}★ · {review.channel}
                          </span>
                          <span>{formatDateTimeUtc(review.reviewedAtUtc)}</span>
                        </div>
                        <div className="review-card-title">{review.title}</div>
                        <p className="review-card-body">{review.body}</p>
                      </article>
                    ))}
                  </div>
                )}
              </section>
            </>
          )}
        </div>
      </div>
    </div>
  );
}
