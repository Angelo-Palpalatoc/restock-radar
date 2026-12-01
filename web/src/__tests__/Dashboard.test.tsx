import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from '../App';
import type {
  DashboardSummaryDto,
  HealthResponse,
  SkuDetailDto,
  SkuOverviewDto,
} from '../types/api';

const mockHealth: HealthResponse = {
  status: 'Healthy',
  totalDurationMs: 14.2,
  checks: [
    { name: 'self', status: 'Healthy', durationMs: 0.2, description: 'API process running' },
    { name: 'postgres', status: 'Healthy', durationMs: 6.4 },
    { name: 'mongodb', status: 'Healthy', durationMs: 7.6 },
  ],
};

const skuOos: SkuOverviewDto = {
  skuCode: 'MAT-001',
  name: 'Non-Slip Kitchen Comfort Mat 20x39',
  category: 'Home & Kitchen',
  primaryChannel: 'Amazon US',
  unitCostUsd: 12.5,
  onHandUnits: 0,
  inboundUnits: 40,
  leadTimeDays: 14,
  safetyStockDays: 7,
  targetCoverDays: 45,
  averageDailySales: 18.5,
  daysOfCover: 0,
  reorderPointUnits: 389,
  recommendedOrderUnits: 793,
  riskLevel: 'OutOfStock',
  latestPriceUsd: 39.99,
  latestRating: 3.9,
  buyBoxOwned: false,
  activeAlertsCount: 2,
  negativeReviewsCount: 6,
};

const skuCritical: SkuOverviewDto = {
  skuCode: 'RUG-204',
  name: 'Washable Runner Rug 2x8 Slate',
  category: 'Flooring',
  primaryChannel: 'Shopify',
  unitCostUsd: 18.0,
  onHandUnits: 45,
  inboundUnits: 0,
  leadTimeDays: 12,
  safetyStockDays: 5,
  targetCoverDays: 40,
  averageDailySales: 9.0,
  daysOfCover: 5.0,
  reorderPointUnits: 153,
  recommendedOrderUnits: 315,
  riskLevel: 'Critical',
  latestPriceUsd: 64.0,
  latestRating: 4.5,
  buyBoxOwned: true,
  activeAlertsCount: 0,
  negativeReviewsCount: 2,
};

const skuHealthy: SkuOverviewDto = {
  skuCode: 'PAD-900',
  name: 'Felt Rug Gripper Pad 5x7',
  category: 'Accessories',
  primaryChannel: 'Amazon US',
  unitCostUsd: 6.2,
  onHandUnits: 620,
  inboundUnits: 100,
  leadTimeDays: 10,
  safetyStockDays: 5,
  targetCoverDays: 35,
  averageDailySales: 8.0,
  daysOfCover: 77.5,
  reorderPointUnits: 120,
  recommendedOrderUnits: 0,
  riskLevel: 'Healthy',
  latestPriceUsd: 24.5,
  latestRating: 4.7,
  buyBoxOwned: true,
  activeAlertsCount: 0,
  negativeReviewsCount: 0,
};

const mockDashboard: DashboardSummaryDto = {
  windowDays: 14,
  totalSkus: 3,
  skusAtRisk: 2,
  outOfStockCount: 1,
  criticalCount: 1,
  warningCount: 0,
  totalRecommendedOrderUnits: 1108,
  estimatedRestockCostUsd: 15582.5,
  activeListingAlertsCount: 2,
  skus: [skuOos, skuCritical, skuHealthy],
  activeAlerts: [
    {
      skuCode: 'MAT-001',
      channel: 'Amazon US',
      alertType: 'BuyBoxLost',
      severity: 'Critical',
      message: 'Lost Buy Box ownership on Amazon US.',
      detectedAtUtc: '2026-11-30T14:00:00Z',
    },
    {
      skuCode: 'MAT-001',
      channel: 'Amazon US',
      alertType: 'RatingDrop',
      severity: 'Warning',
      message: 'Rating fell from 4.3 to 3.9 (-0.4 stars).',
      detectedAtUtc: '2026-11-30T14:00:00Z',
    },
  ],
  reviewSummary: {
    analyzerMode: 'Deterministic',
    totalReviewsAnalyzed: 20,
    negativeReviewsCount: 8,
    themes: [
      {
        theme: 'Slipping / Grip Failure',
        mentionCount: 5,
        shareOfNegativeReviews: 0.63,
        sampleExcerpts: ['Slides across tile: Moves around every time I step on it.'],
      },
      {
        theme: 'Edge Curling / Warping',
        mentionCount: 3,
        shareOfNegativeReviews: 0.38,
        sampleExcerpts: ['Corners lift up: Will not lie flat after a week.'],
      },
    ],
  },
};

const mockRugDetail: SkuDetailDto = {
  overview: skuCritical,
  dailySales: [
    { saleDate: '2026-11-27', unitsSold: 8, revenueUsd: 512 },
    { saleDate: '2026-11-28', unitsSold: 10, revenueUsd: 640 },
    { saleDate: '2026-11-29', unitsSold: 9, revenueUsd: 576 },
    { saleDate: '2026-11-30', unitsSold: 11, revenueUsd: 704 },
  ],
  adjustments: [
    {
      id: 10,
      deltaUnits: -5,
      previousOnHand: 50,
      newOnHand: 45,
      reason: 'Cycle count shrinkage',
      createdAtUtc: '2026-11-29T10:15:00Z',
    },
  ],
  snapshots: [
    {
      skuCode: 'RUG-204',
      channel: 'Shopify',
      capturedAtUtc: '2026-11-30T12:00:00Z',
      priceUsd: 64.0,
      rating: 4.5,
      reviewCount: 118,
      buyBoxOwned: true,
      bsrRank: 4120,
      attributes: { material: 'Cotton Blend' },
    },
  ],
  activeAlerts: [],
  reviewSummary: {
    analyzerMode: 'Deterministic',
    totalReviewsAnalyzed: 6,
    negativeReviewsCount: 2,
    themes: [
      {
        theme: 'Edge Curling / Warping',
        mentionCount: 2,
        shareOfNegativeReviews: 1.0,
        sampleExcerpts: ['Corners curl slightly after wash.'],
      },
    ],
  },
  recentReviews: [
    {
      skuCode: 'RUG-204',
      channel: 'Shopify',
      rating: 2,
      title: 'Corners curl',
      body: 'Nice pattern but the corners curl up on hardwood.',
      reviewedAtUtc: '2026-11-28T09:00:00Z',
    },
  ],
};

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

afterEach(() => {
  vi.restoreAllMocks();
});

describe('Restock Radar Dashboard', () => {
  it('renders KPIs, health readiness, SKU table, listing alerts, and review themes', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith('/api/status')) return jsonResponse(mockHealth);
      if (url.includes('/api/dashboard')) return jsonResponse(mockDashboard);
      return jsonResponse({ error: 'Not found' }, 404);
    });

    render(<App />);

    const table = await screen.findByRole('table');
    expect(within(table).getByText('MAT-001')).toBeInTheDocument();
    expect(within(table).getByText('RUG-204')).toBeInTheDocument();
    expect(within(table).getByText('PAD-900')).toBeInTheDocument();

    // Health status pill shows Postgres & Mongo readiness
    expect(await screen.findByText('PG: OK')).toBeInTheDocument();
    expect(screen.getByText('Mongo: OK')).toBeInTheDocument();

    // KPI tiles
    expect(screen.getByText('1,108')).toBeInTheDocument();
    expect(screen.getByText(/Est\. PO cost \$15,582\.50/)).toBeInTheDocument();
    expect(screen.getByText('40%')).toBeInTheDocument();

    // Listing regression feed & review themes
    const signalsRail = screen.getByRole('complementary', {
      name: /Marketplace and review signals/i,
    });
    expect(within(signalsRail).getByText('Lost Buy Box ownership on Amazon US.')).toBeInTheDocument();
    expect(within(signalsRail).getByText('Slipping / Grip Failure')).toBeInTheDocument();
    expect(within(signalsRail).getByText('Deterministic')).toBeInTheDocument();
    expect(fetchMock).toHaveBeenCalled();
  });

  it('filters SKUs by risk level, channel, and search query', async () => {
    const user = userEvent.setup();
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith('/api/status')) return jsonResponse(mockHealth);
      if (url.includes('/api/dashboard')) return jsonResponse(mockDashboard);
      return jsonResponse({ error: 'Not found' }, 404);
    });

    render(<App />);
    const table = await screen.findByRole('table');
    expect(within(table).getByText('MAT-001')).toBeInTheDocument();

    // Filter by Critical risk pill
    const filterGroup = screen.getByRole('group', { name: /Filter SKUs by risk status/i });
    await user.click(within(filterGroup).getByRole('button', { name: /Critical/i }));

    expect(within(table).getByText('RUG-204')).toBeInTheDocument();
    expect(within(table).queryByText('PAD-900')).not.toBeInTheDocument();
    expect(within(table).queryByText('MAT-001')).not.toBeInTheDocument();

    // Reset to All and search by product name
    await user.click(within(filterGroup).getByRole('button', { name: /^All/i }));
    const searchInput = screen.getByLabelText(/Search SKUs by code or product name/i);
    await user.type(searchInput, 'Gripper');

    expect(within(table).getByText('PAD-900')).toBeInTheDocument();
    expect(within(table).queryByText('RUG-204')).not.toBeInTheDocument();

    // Clear search and filter by channel
    await user.clear(searchInput);
    await user.selectOptions(screen.getByLabelText(/Filter by channel/i), 'Shopify');
    expect(within(table).getByText('RUG-204')).toBeInTheDocument();
    expect(within(table).queryByText('PAD-900')).not.toBeInTheDocument();
  });

  it('opens SKU detail drawer, submits an inventory adjustment, refreshes UI state, and closes on Escape', async () => {
    const user = userEvent.setup();

    const updatedRugOverview: SkuOverviewDto = {
      ...skuCritical,
      onHandUnits: 245,
      daysOfCover: 27.2,
      recommendedOrderUnits: 115,
      riskLevel: 'Healthy',
    };

    const updatedRugDetail: SkuDetailDto = {
      ...mockRugDetail,
      overview: updatedRugOverview,
      adjustments: [
        {
          id: 11,
          deltaUnits: 200,
          previousOnHand: 45,
          newOnHand: 245,
          reason: 'Received warehouse transfer',
          createdAtUtc: '2026-11-30T16:10:00Z',
        },
        ...mockRugDetail.adjustments,
      ],
    };

    let detailCallCount = 0;
    const postCalls: Array<{ url: string; body: unknown }> = [];

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input);
      if (url.endsWith('/api/status')) return jsonResponse(mockHealth);
      if (url.includes('/api/dashboard')) return jsonResponse(mockDashboard);
      if (url.includes('/api/skus/RUG-204/inventory-adjustments') && init?.method === 'POST') {
        postCalls.push({ url, body: JSON.parse(String(init.body)) });
        return jsonResponse(updatedRugOverview);
      }
      if (url.includes('/api/skus/RUG-204')) {
        detailCallCount += 1;
        return jsonResponse(detailCallCount === 1 ? mockRugDetail : updatedRugDetail);
      }
      return jsonResponse({ error: 'Not found' }, 404);
    });

    render(<App />);
    await screen.findByText('RUG-204');

    // Click row to open SKU detail drawer
    await user.click(screen.getByRole('row', { name: /Inspect RUG-204/i }));

    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText('Washable Runner Rug 2x8 Slate')).toBeInTheDocument();
    expect(
      within(dialog).getByRole('img', { name: /4-day daily sales trend/i }),
    ).toBeInTheDocument();
    expect(within(dialog).getByText('Cycle count shrinkage')).toBeInTheDocument();

    // Submit inventory adjustment
    await user.type(within(dialog).getByLabelText(/Delta Units/i), '200');
    await user.type(
      within(dialog).getByLabelText(/Audit Reason/i),
      'Received warehouse transfer',
    );
    await user.click(within(dialog).getByRole('button', { name: /Apply Adjustment/i }));

    // Assert exact POST payload
    await waitFor(() => expect(postCalls).toHaveLength(1));
    expect(postCalls[0].body).toEqual({
      deltaUnits: 200,
      reason: 'Received warehouse transfer',
      windowDays: 14,
    });

    // Verify immediate UI state refresh in drawer and table/KPIs
    expect(
      await within(dialog).findByText(/Inventory updated \(\+200 units → 245 on hand\)/i),
    ).toBeInTheDocument();
    expect(within(dialog).getByText('Received warehouse transfer')).toBeInTheDocument();

    // Dashboard KPI recalculated: recommended order units dropped from 1,108 to 908 (793 + 115)
    expect(screen.getByText('908')).toBeInTheDocument();

    // Close drawer with Escape key
    await user.keyboard('{Escape}');
    await waitFor(() => {
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });
  });

  it('displays API error state cleanly and recovers when Retry is clicked', async () => {
    const user = userEvent.setup();
    let dashboardAttempts = 0;

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith('/api/status')) return jsonResponse(mockHealth);
      if (url.includes('/api/dashboard')) {
        dashboardAttempts += 1;
        if (dashboardAttempts === 1) {
          return jsonResponse(
            { title: 'Database unavailable', detail: 'Postgres connection timed out.' },
            400,
          );
        }
        return jsonResponse(mockDashboard);
      }
      return jsonResponse({ error: 'Not found' }, 404);
    });

    render(<App />);

    const alert = await screen.findByRole('alert');
    expect(within(alert).getByText(/Failed to load Restock Radar dashboard/i)).toBeInTheDocument();
    expect(within(alert).getByText(/Postgres connection timed out\./i)).toBeInTheDocument();

    await user.click(within(alert).getByRole('button', { name: /Retry/i }));

    const table = await screen.findByRole('table');
    expect(within(table).getByText('MAT-001')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('surfaces inventory adjustment validation errors cleanly without mutating state', async () => {
    const user = userEvent.setup();
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith('/api/status')) return jsonResponse(mockHealth);
      if (url.includes('/api/dashboard')) return jsonResponse(mockDashboard);
      if (url.includes('/api/skus/RUG-204')) return jsonResponse(mockRugDetail);
      return jsonResponse({ error: 'Not found' }, 404);
    });

    render(<App />);
    await screen.findByRole('table');
    await user.click(screen.getByRole('row', { name: /Inspect RUG-204/i }));

    const dialog = await screen.findByRole('dialog');
    await user.type(within(dialog).getByLabelText(/Delta Units/i), '-100');
    await user.type(within(dialog).getByLabelText(/Audit Reason/i), 'Over-deduction test');
    await user.click(within(dialog).getByRole('button', { name: /Apply Adjustment/i }));

    expect(
      await within(dialog).findByRole('alert'),
    ).toHaveTextContent(/would result in negative inventory/i);
  });

  it('sorts SKU table columns with accessible aria-sort states', async () => {
    const user = userEvent.setup();
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith('/api/status')) return jsonResponse(mockHealth);
      if (url.includes('/api/dashboard')) return jsonResponse(mockDashboard);
      return jsonResponse({ error: 'Not found' }, 404);
    });

    render(<App />);
    const table = await screen.findByRole('table');

    const getRowOrder = () =>
      within(table)
        .getAllByRole('row')
        .slice(1)
        .map((row) => row.getAttribute('aria-label') ?? '');

    // Default sort: Risk descending (MAT-001 OutOfStock, RUG-204 Critical, PAD-900 Healthy)
    const riskHeader = within(table).getByRole('columnheader', { name: /Risk/i });
    const onHandHeader = within(table).getByRole('columnheader', { name: /On Hand/i });
    const coverHeader = within(table).getByRole('columnheader', { name: /Days of Cover/i });

    expect(riskHeader).toHaveAttribute('aria-sort', 'descending');
    expect(onHandHeader).toHaveAttribute('aria-sort', 'none');
    expect(getRowOrder().map((label) => label.split(' ')[1])).toEqual([
      'MAT-001',
      'RUG-204',
      'PAD-900',
    ]);

    // Click On Hand -> descending (620, 45, 0)
    await user.click(within(onHandHeader).getByRole('button', { name: /On Hand/i }));
    expect(onHandHeader).toHaveAttribute('aria-sort', 'descending');
    expect(riskHeader).toHaveAttribute('aria-sort', 'none');
    expect(getRowOrder().map((label) => label.split(' ')[1])).toEqual([
      'PAD-900',
      'RUG-204',
      'MAT-001',
    ]);

    // Click On Hand again -> ascending (0, 45, 620)
    await user.click(within(onHandHeader).getByRole('button', { name: /On Hand/i }));
    expect(onHandHeader).toHaveAttribute('aria-sort', 'ascending');
    expect(getRowOrder().map((label) => label.split(' ')[1])).toEqual([
      'MAT-001',
      'RUG-204',
      'PAD-900',
    ]);

    // Click Days of Cover -> ascending (0, 5.0, 77.5), then click again -> descending (77.5, 5.0, 0)
    await user.click(within(coverHeader).getByRole('button', { name: /Days of Cover/i }));
    expect(coverHeader).toHaveAttribute('aria-sort', 'ascending');
    expect(getRowOrder().map((label) => label.split(' ')[1])).toEqual([
      'MAT-001',
      'RUG-204',
      'PAD-900',
    ]);

    await user.click(within(coverHeader).getByRole('button', { name: /Days of Cover/i }));
    expect(coverHeader).toHaveAttribute('aria-sort', 'descending');
    expect(getRowOrder().map((label) => label.split(' ')[1])).toEqual([
      'PAD-900',
      'RUG-204',
      'MAT-001',
    ]);
  });

  it('clears stale health tooltip on failed refresh and clears stale SKU detail on SKU switch error', async () => {
    const user = userEvent.setup();
    let healthCalls = 0;

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith('/api/status')) {
        healthCalls += 1;
        if (healthCalls === 1) return jsonResponse(mockHealth);
        throw new Error('Network down');
      }
      if (url.includes('/api/dashboard')) return jsonResponse(mockDashboard);
      if (url.includes('/api/skus/RUG-204')) return jsonResponse(mockRugDetail);
      if (url.includes('/api/skus/MAT-001')) {
        return jsonResponse({ detail: 'SKU service timed out.' }, 503);
      }
      return jsonResponse({ error: 'Not found' }, 404);
    });

    render(<App />);
    await screen.findByRole('table');

    // Trigger refresh -> status check fails; tooltip must not show stale healthy checks
    await user.click(screen.getByRole('button', { name: /Refresh/i }));
    const unavailablePill = await screen.findByLabelText(/System health: Status unavailable/i);
    expect(unavailablePill).toHaveAttribute('title', 'Could not load service status');

    // Open RUG-204, close, then open MAT-001 (which errors): RUG-204 details must not appear
    await user.click(screen.getByRole('row', { name: /Inspect RUG-204/i }));
    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByText('Washable Runner Rug 2x8 Slate')).toBeInTheDocument();

    await user.click(within(dialog).getByRole('button', { name: /Close SKU detail drawer/i }));
    await user.click(screen.getByRole('row', { name: /Inspect MAT-001/i }));

    const nextDialog = await screen.findByRole('dialog');
    expect(await within(nextDialog).findByText(/SKU service timed out\./i)).toBeInTheDocument();
    expect(
      within(nextDialog).queryByText('Washable Runner Rug 2x8 Slate'),
    ).not.toBeInTheDocument();
    expect(
      within(nextDialog).queryByRole('button', { name: /Apply Adjustment/i }),
    ).not.toBeInTheDocument();
  });
});
