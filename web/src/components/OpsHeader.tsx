import type { HealthResponse, VelocityWindowDays } from '../types/api';

const WINDOWS: VelocityWindowDays[] = [7, 14, 30];

interface OpsHeaderProps {
  windowDays: VelocityWindowDays;
  onWindowChange: (days: VelocityWindowDays) => void;
  health: HealthResponse | null;
  healthError: boolean;
  isRefreshing: boolean;
  onRefresh: () => void;
}

function getCheckStatus(health: HealthResponse | null, name: string): string {
  if (!health) return 'Unknown';
  const match = health.checks.find(
    (c) => c.name.toLowerCase() === name.toLowerCase(),
  );
  return match?.status ?? 'Unknown';
}

export function OpsHeader({
  windowDays,
  onWindowChange,
  health,
  healthError,
  isRefreshing,
  onRefresh,
}: OpsHeaderProps) {
  const overallStatus = healthError
    ? 'Unreachable'
    : (health?.status ?? 'Checking');

  const pgStatus = healthError ? 'Unknown' : getCheckStatus(health, 'postgres');
  const mongoStatus = healthError ? 'Unknown' : getCheckStatus(health, 'mongodb');

  const pillTone = healthError
    ? 'is-unhealthy'
    : overallStatus === 'Healthy'
      ? 'is-healthy'
      : overallStatus === 'Degraded'
        ? 'is-degraded'
        : overallStatus === 'Unhealthy'
          ? 'is-unhealthy'
          : '';

  const statusTooltip = healthError
    ? 'Unable to reach /health endpoint'
    : health
      ? health.checks
          .map((c) => `${c.name}: ${c.status} (${c.durationMs}ms)`)
          .join(' | ')
      : 'Checking service readiness';

  return (
    <header className="ops-header">
      <div className="ops-header-inner">
        <div className="brand-block">
          <div className="brand-mark" aria-hidden="true">
            <svg width="18" height="18" viewBox="0 0 18 18" fill="none">
              <rect x="2" y="2" width="14" height="14" rx="2" stroke="currentColor" strokeWidth="1.5" />
              <path d="M2 7.5H16" stroke="currentColor" strokeWidth="1.25" />
              <path d="M7.5 7.5V16" stroke="currentColor" strokeWidth="1.25" />
              <circle cx="12" cy="11.75" r="1.75" fill="currentColor" />
            </svg>
          </div>
          <div>
            <h1 className="brand-title">Restock Radar</h1>
            <p className="brand-subtitle">Omnichannel Inventory &amp; Listing Ops</p>
          </div>
        </div>

        <div className="header-controls">
          <div
            className="window-group"
            role="group"
            aria-label="Trailing sales velocity window"
          >
            <span className="window-group-label">Velocity</span>
            {WINDOWS.map((days) => (
              <button
                key={days}
                type="button"
                className="window-btn tabular"
                aria-pressed={windowDays === days}
                onClick={() => onWindowChange(days)}
              >
                {days}d
              </button>
            ))}
          </div>

          <button
            type="button"
            className="btn-secondary"
            onClick={onRefresh}
            disabled={isRefreshing}
          >
            {isRefreshing ? 'Refreshing…' : 'Refresh'}
          </button>

          <div
            className={`health-pill ${pillTone}`}
            title={statusTooltip}
            aria-label={
              healthError
                ? 'System health: Unreachable'
                : `System health: ${overallStatus}, Postgres ${pgStatus}, MongoDB ${mongoStatus}`
            }
          >
            <span className="health-dot" aria-hidden="true" />
            <span>{overallStatus}</span>
            {health && !healthError && (
              <span className="health-deps">
                <span>PG: {pgStatus === 'Healthy' ? 'OK' : pgStatus}</span>
                <span>Mongo: {mongoStatus === 'Healthy' ? 'OK' : mongoStatus}</span>
              </span>
            )}
          </div>
        </div>
      </div>
    </header>
  );
}
