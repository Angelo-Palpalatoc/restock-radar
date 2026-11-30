import type { DailySalePointDto } from '../types/api';
import { formatCurrency, formatDecimal, formatShortDate, formatUnits } from '../utils/format';

interface SparklineChartProps {
  points: DailySalePointDto[];
}

export function SparklineChart({ points }: SparklineChartProps) {
  if (points.length === 0) {
    return (
      <div className="sparkline-box">
        <p className="panel-subtitle" style={{ margin: 0 }}>
          No daily sales recorded in this period.
        </p>
      </div>
    );
  }

  const width = 540;
  const height = 92;
  const padX = 6;
  const padY = 10;
  const innerW = width - padX * 2;
  const innerH = height - padY * 2;

  const units = points.map((p) => p.unitsSold);
  const peakUnits = Math.max(...units, 0);
  const scaleMax = Math.max(peakUnits, 1);
  const totalUnits = units.reduce((sum, v) => sum + v, 0);
  const totalRevenue = points.reduce((sum, p) => sum + p.revenueUsd, 0);
  const avgUnits = totalUnits / points.length;

  const coords = points.map((p, index) => {
    const x =
      points.length === 1
        ? width / 2
        : padX + (index / (points.length - 1)) * innerW;
    const y = padY + innerH - (p.unitsSold / scaleMax) * innerH;
    return { x, y, point: p };
  });

  const linePath = coords
    .map((c, idx) => `${idx === 0 ? 'M' : 'L'} ${c.x.toFixed(1)} ${c.y.toFixed(1)}`)
    .join(' ');

  const areaPath = `${linePath} L ${coords[coords.length - 1].x.toFixed(1)} ${(
    height - padY
  ).toFixed(1)} L ${coords[0].x.toFixed(1)} ${(height - padY).toFixed(1)} Z`;

  const firstDate = formatShortDate(points[0].saleDate);
  const lastDate = formatShortDate(points[points.length - 1].saleDate);

  return (
    <div className="sparkline-box">
      <div className="sparkline-meta tabular">
        <span>
          <strong>{formatUnits(totalUnits)}</strong> units ({points.length}d total) ·{' '}
          <strong>{formatDecimal(avgUnits)}</strong>/day avg
        </span>
        <span>
          Peak <strong>{formatUnits(peakUnits)}</strong>/day · Rev{' '}
          <strong>{formatCurrency(totalRevenue)}</strong>
        </span>
      </div>

      <svg
        className="sparkline-svg"
        viewBox={`0 0 ${width} ${height}`}
        preserveAspectRatio="none"
        role="img"
        aria-label={`${points.length}-day daily sales trend from ${firstDate} to ${lastDate}: ${totalUnits} total units sold, peak ${peakUnits} units per day`}
      >
        <line
          x1={padX}
          y1={padY}
          x2={width - padX}
          y2={padY}
          stroke="#E4E4E0"
          strokeWidth="1"
          strokeDasharray="3 3"
        />
        <line
          x1={padX}
          y1={padY + innerH / 2}
          x2={width - padX}
          y2={padY + innerH / 2}
          stroke="#E4E4E0"
          strokeWidth="1"
          strokeDasharray="3 3"
        />
        <line
          x1={padX}
          y1={height - padY}
          x2={width - padX}
          y2={height - padY}
          stroke="#CFCFC8"
          strokeWidth="1"
        />

        <path d={areaPath} fill="rgba(20, 20, 19, 0.07)" />
        <path
          d={linePath}
          fill="none"
          stroke="#141413"
          strokeWidth="1.75"
          strokeLinejoin="round"
          strokeLinecap="round"
        />

        {coords.map((c) => (
          <circle
            key={c.point.saleDate}
            cx={c.x}
            cy={c.y}
            r="2.2"
            fill="#141413"
          >
            <title>
              {formatShortDate(c.point.saleDate)}: {c.point.unitsSold} units (
              {formatCurrency(c.point.revenueUsd)})
            </title>
          </circle>
        ))}
      </svg>

      <div className="sparkline-axis tabular">
        <span>{firstDate}</span>
        <span>0–{formatUnits(peakUnits)} units/day</span>
        <span>{lastDate}</span>
      </div>
    </div>
  );
}
