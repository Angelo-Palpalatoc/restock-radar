export type RestockRiskLevel =
  | 'OutOfStock'
  | 'Critical'
  | 'Warning'
  | 'Healthy'
  | 'NoVelocity';

export type ListingAlertType = 'RatingDrop' | 'PriceShift' | 'BuyBoxLost';

export type AlertSeverity = 'Warning' | 'Critical';

export type VelocityWindowDays = 7 | 14 | 30;

export interface HealthCheckItem {
  name: string;
  status: string;
  durationMs: number;
  description?: string | null;
}

export interface HealthResponse {
  status: string;
  totalDurationMs: number;
  checks: HealthCheckItem[];
}

export interface SkuOverviewDto {
  skuCode: string;
  name: string;
  category: string;
  primaryChannel: string;
  unitCostUsd: number;
  onHandUnits: number;
  inboundUnits: number;
  leadTimeDays: number;
  safetyStockDays: number;
  targetCoverDays: number;
  averageDailySales: number;
  daysOfCover: number | null;
  reorderPointUnits: number;
  recommendedOrderUnits: number;
  riskLevel: RestockRiskLevel;
  latestPriceUsd: number | null;
  latestRating: number | null;
  buyBoxOwned: boolean | null;
  activeAlertsCount: number;
  negativeReviewsCount: number;
}

export interface ListingRegressionAlert {
  skuCode: string;
  channel: string;
  alertType: ListingAlertType;
  severity: AlertSeverity;
  message: string;
  detectedAtUtc: string;
}

export interface ReviewThemeCluster {
  theme: string;
  mentionCount: number;
  shareOfNegativeReviews: number;
  sampleExcerpts: string[];
}

export interface ReviewThemeSummary {
  analyzerMode: string;
  totalReviewsAnalyzed: number;
  negativeReviewsCount: number;
  themes: ReviewThemeCluster[];
}

export interface DashboardSummaryDto {
  windowDays: number;
  totalSkus: number;
  skusAtRisk: number;
  outOfStockCount: number;
  criticalCount: number;
  warningCount: number;
  totalRecommendedOrderUnits: number;
  estimatedRestockCostUsd: number;
  activeListingAlertsCount: number;
  skus: SkuOverviewDto[];
  activeAlerts: ListingRegressionAlert[];
  reviewSummary: ReviewThemeSummary;
}

export interface DailySalePointDto {
  saleDate: string;
  unitsSold: number;
  revenueUsd: number;
}

export interface InventoryAdjustmentDto {
  id: number;
  deltaUnits: number;
  previousOnHand: number;
  newOnHand: number;
  reason: string;
  createdAtUtc: string;
}

export interface ListingSnapshotDto {
  skuCode: string;
  channel: string;
  capturedAtUtc: string;
  priceUsd: number;
  rating: number;
  reviewCount: number;
  buyBoxOwned: boolean;
  bsrRank: number | null;
  attributes: Record<string, string>;
}

export interface ReviewRecordDto {
  skuCode: string;
  channel: string;
  rating: number;
  title: string;
  body: string;
  reviewedAtUtc: string;
}

export interface SkuDetailDto {
  overview: SkuOverviewDto;
  dailySales: DailySalePointDto[];
  adjustments: InventoryAdjustmentDto[];
  snapshots: ListingSnapshotDto[];
  activeAlerts: ListingRegressionAlert[];
  reviewSummary: ReviewThemeSummary;
  recentReviews: ReviewRecordDto[];
}

export interface AdjustInventoryRequest {
  deltaUnits: number;
  reason: string;
  windowDays: number;
}
