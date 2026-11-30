import type { AlertSeverity, RestockRiskLevel } from '../types/api';
import { formatRiskLabel } from '../utils/format';

interface RiskBadgeProps {
  level: RestockRiskLevel;
}

export function RiskBadge({ level }: RiskBadgeProps) {
  return (
    <span className={`status-badge risk-${level}`}>
      {formatRiskLabel(level)}
    </span>
  );
}

interface SeverityBadgeProps {
  severity: AlertSeverity;
}

export function SeverityBadge({ severity }: SeverityBadgeProps) {
  return (
    <span className={`status-badge severity-${severity}`}>
      {severity}
    </span>
  );
}
