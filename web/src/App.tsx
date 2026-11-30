import { useCallback, useEffect, useState } from 'react';
import {
  ApiError,
  fetchDashboard,
  fetchHealth,
  fetchSkuDetail,
} from './api/client';
import { KpiStrip } from './components/KpiStrip';
import { OpsHeader } from './components/OpsHeader';
import { OpsSignalsPanel } from './components/OpsSignalsPanel';
import { SkuDetailDrawer } from './components/SkuDetailDrawer';
import { SkuTable, type RiskFilter } from './components/SkuTable';
import type {
  DashboardSummaryDto,
  HealthResponse,
  SkuDetailDto,
  SkuOverviewDto,
  VelocityWindowDays,
} from './types/api';
import { patchDashboardWithSku } from './utils/format';

export function App() {
  const [windowDays, setWindowDays] = useState<VelocityWindowDays>(14);
  const [refreshTick, setRefreshTick] = useState(0);

  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [healthError, setHealthError] = useState(false);

  const [dashboard, setDashboard] = useState<DashboardSummaryDto | null>(null);
  const [isLoadingDashboard, setIsLoadingDashboard] = useState(true);
  const [dashboardError, setDashboardError] = useState<string | null>(null);

  const [searchQuery, setSearchQuery] = useState('');
  const [riskFilter, setRiskFilter] = useState<RiskFilter>('All');
  const [channelFilter, setChannelFilter] = useState('ALL');

  const [selectedSkuCode, setSelectedSkuCode] = useState<string | null>(null);
  const [skuDetail, setSkuDetail] = useState<SkuDetailDto | null>(null);
  const [isLoadingDetail, setIsLoadingDetail] = useState(false);
  const [detailError, setDetailError] = useState<string | null>(null);
  const [detailRefreshTick, setDetailRefreshTick] = useState(0);

  const loadHealth = useCallback(async (signal?: AbortSignal) => {
    try {
      const data = await fetchHealth(signal);
      setHealth(data);
      setHealthError(false);
    } catch (err) {
      if (err instanceof DOMException && err.name === 'AbortError') return;
      setHealthError(true);
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    setIsLoadingDashboard(true);
    setDashboardError(null);

    void loadHealth(controller.signal);

    fetchDashboard(windowDays, controller.signal)
      .then((data) => {
        setDashboard(data);
        setDashboardError(null);
      })
      .catch((err: unknown) => {
        if (err instanceof DOMException && err.name === 'AbortError') return;
        const message =
          err instanceof ApiError || err instanceof Error
            ? err.message
            : 'Unable to load operations dashboard.';
        setDashboardError(message);
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setIsLoadingDashboard(false);
        }
      });

    return () => controller.abort();
  }, [windowDays, refreshTick, loadHealth]);

  useEffect(() => {
    if (!selectedSkuCode) {
      setSkuDetail(null);
      setDetailError(null);
      setIsLoadingDetail(false);
      return;
    }

    const controller = new AbortController();
    setIsLoadingDetail(true);
    setDetailError(null);

    fetchSkuDetail(selectedSkuCode, windowDays, controller.signal)
      .then((data) => {
        setSkuDetail(data);
        setDetailError(null);
      })
      .catch((err: unknown) => {
        if (err instanceof DOMException && err.name === 'AbortError') return;
        const message =
          err instanceof ApiError || err instanceof Error
            ? err.message
            : `Unable to load details for ${selectedSkuCode}.`;
        setDetailError(message);
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setIsLoadingDetail(false);
        }
      });

    return () => controller.abort();
  }, [selectedSkuCode, windowDays, detailRefreshTick]);

  const handleRefresh = useCallback(() => {
    setRefreshTick((n) => n + 1);
    if (selectedSkuCode) {
      setDetailRefreshTick((n) => n + 1);
    }
  }, [selectedSkuCode]);

  const handleInventoryAdjusted = useCallback(
    async (
      updatedOverview: SkuOverviewDto,
      appliedDelta: number,
      appliedReason: string,
    ) => {
      setDashboard((prev) =>
        prev ? patchDashboardWithSku(prev, updatedOverview) : prev,
      );

      setSkuDetail((prev) => {
        if (!prev || prev.overview.skuCode !== updatedOverview.skuCode) {
          return prev;
        }
        return {
          ...prev,
          overview: updatedOverview,
          adjustments: [
            {
              id: -Date.now(),
              deltaUnits: appliedDelta,
              previousOnHand: prev.overview.onHandUnits,
              newOnHand: updatedOverview.onHandUnits,
              reason: appliedReason,
              createdAtUtc: new Date().toISOString(),
            },
            ...prev.adjustments,
          ],
        };
      });

      // Re-fetch authoritative SKU detail (audit log IDs & timestamps) silently
      try {
        const refreshed = await fetchSkuDetail(
          updatedOverview.skuCode,
          windowDays,
        );
        setSkuDetail(refreshed);
        setDashboard((prev) =>
          prev ? patchDashboardWithSku(prev, refreshed.overview) : prev,
        );
      } catch {
        // Keep the optimistic-confirmed state returned by the POST response
      }
    },
    [windowDays],
  );

  return (
    <div className="app-shell">
      <OpsHeader
        windowDays={windowDays}
        onWindowChange={setWindowDays}
        health={health}
        healthError={healthError}
        isRefreshing={isLoadingDashboard}
        onRefresh={handleRefresh}
      />

      <main className="main-content">
        {dashboardError && (
          <div className="error-banner" role="alert">
            <div>
              <h2 className="error-banner-title">
                Failed to load Restock Radar dashboard
              </h2>
              <p className="error-banner-detail">{dashboardError}</p>
            </div>
            <button
              type="button"
              className="btn-primary"
              onClick={handleRefresh}
            >
              Retry
            </button>
          </div>
        )}

        {isLoadingDashboard && !dashboard && !dashboardError && (
          <section className="panel-card" aria-busy="true" aria-label="Loading dashboard">
            <div className="state-box">
              Loading inventory forecasts, listing regressions, and review signals…
            </div>
          </section>
        )}

        {dashboard && (
          <>
            <KpiStrip dashboard={dashboard} />

            <div className="workspace-grid">
              <SkuTable
                skus={dashboard.skus}
                windowDays={dashboard.windowDays}
                searchQuery={searchQuery}
                onSearchChange={setSearchQuery}
                riskFilter={riskFilter}
                onRiskFilterChange={setRiskFilter}
                channelFilter={channelFilter}
                onChannelFilterChange={setChannelFilter}
                selectedSkuCode={selectedSkuCode}
                onSelectSku={setSelectedSkuCode}
              />

              <OpsSignalsPanel
                alerts={dashboard.activeAlerts}
                reviewSummary={dashboard.reviewSummary}
                onSelectSku={setSelectedSkuCode}
              />
            </div>
          </>
        )}
      </main>

      {selectedSkuCode && (
        <SkuDetailDrawer
          skuCode={selectedSkuCode}
          windowDays={windowDays}
          detail={skuDetail}
          isLoading={isLoadingDetail}
          error={detailError}
          onRetry={() => setDetailRefreshTick((n) => n + 1)}
          onClose={() => setSelectedSkuCode(null)}
          onInventoryAdjusted={handleInventoryAdjusted}
        />
      )}
    </div>
  );
}

export default App;
