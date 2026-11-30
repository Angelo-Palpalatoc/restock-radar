using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using RestockRadar.Api.Contracts;
using RestockRadar.Domain.Forecasting;
using RestockRadar.Domain.Listings;
using RestockRadar.Infrastructure.Services;
using Testcontainers.MongoDb;
using Testcontainers.PostgreSql;

namespace RestockRadar.Api.IntegrationTests;

public sealed class PolyglotStackFixture : IAsyncLifetime
{
    public PostgreSqlContainer Postgres { get; } = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("restock_radar_test")
        .WithUsername("radar")
        .WithPassword("radar_test_password")
        .Build();

    public MongoDbContainer Mongo { get; } = new MongoDbBuilder()
        .WithImage("mongo:7")
        .Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(Postgres.StartAsync(), Mongo.StartAsync());

        Factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:Postgres", Postgres.GetConnectionString());
                builder.UseSetting("Mongo:ConnectionString", Mongo.GetConnectionString());
                builder.UseSetting("Mongo:DatabaseName", "restock_radar_test");
                builder.UseSetting("AutoMigrateAndSeed", "true");
            });
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }

        await Task.WhenAll(Postgres.DisposeAsync().AsTask(), Mongo.DisposeAsync().AsTask());
    }
}

public sealed class OperationsApiIntegrationTests(PolyglotStackFixture fixture)
    : IClassFixture<PolyglotStackFixture>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task HealthEndpoint_ReportsHealthyForPostgresAndMongo()
    {
        using var client = fixture.Factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("postgres", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("mongodb", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetDashboard_ReturnsSeededSkusAlertsAndReviewThemes()
    {
        using var client = fixture.Factory.CreateClient();

        var dashboard = await client.GetFromJsonAsync<DashboardSummaryDto>("/api/dashboard?windowDays=14", JsonOptions);

        Assert.NotNull(dashboard);
        Assert.Equal(8, dashboard.TotalSkus);
        Assert.True(dashboard.SkusAtRisk >= 4);
        Assert.NotEmpty(dashboard.ActiveAlerts);
        Assert.NotEmpty(dashboard.ReviewSummary.Themes);
        Assert.Equal("Deterministic", dashboard.ReviewSummary.AnalyzerMode);
    }

    [Fact]
    public async Task AdjustInventory_PersistsAuditAndRecalculatesRiskLevel()
    {
        using var client = fixture.Factory.CreateClient();

        var request = new AdjustInventoryRequest(DeltaUnits: 900, Reason: "Emergency air-freight replenishment received");
        var response = await client.PostAsJsonAsync("/api/skus/HV-RUG-3048/inventory-adjustments", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<SkuOverviewDto>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal(900, updated.OnHandUnits);
        Assert.Equal(RestockRiskLevel.Healthy, updated.RiskLevel);

        var detail = await client.GetFromJsonAsync<SkuDetailDto>("/api/skus/HV-RUG-3048", JsonOptions);
        Assert.NotNull(detail);
        Assert.Contains(detail.Adjustments, a => a.Reason.Contains("air-freight", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AdjustInventory_RejectsNegativeResultingStock()
    {
        using var client = fixture.Factory.CreateClient();

        var request = new AdjustInventoryRequest(DeltaUnits: -99999, Reason: "Invalid shrinkage test");
        var response = await client.PostAsJsonAsync("/api/skus/HV-BOWL-LG/inventory-adjustments", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AdjustInventory_RejectsOversizedReasonWith400Not500()
    {
        using var client = fixture.Factory.CreateClient();

        var oversizedReason = new string('x', 250);
        var request = new AdjustInventoryRequest(DeltaUnits: 5, Reason: oversizedReason);
        var response = await client.PostAsJsonAsync("/api/skus/HV-BOWL-LG/inventory-adjustments", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task IngestSnapshot_DetectsRegressionAgainstPreviousMongoSnapshot()
    {
        using var client = fixture.Factory.CreateClient();

        var request = new CreateListingSnapshotRequest(
            Channel: "Amazon US",
            PriceUsd: 15.99m,
            Rating: 4.1m,
            ReviewCount: 950,
            BuyBoxOwned: false,
            BsrRank: 620,
            Attributes: new Dictionary<string, string>(StringComparer.Ordinal) { ["note"] = "integration-test" });

        var response = await client.PostAsJsonAsync("/api/skus/HV-BOWL-LG/snapshots", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<IngestSnapshotResultDto>(JsonOptions);
        Assert.NotNull(result);
        Assert.Contains(result.DetectedAlerts, a => a.AlertType == ListingAlertType.RatingDrop);
        Assert.Contains(result.DetectedAlerts, a => a.AlertType == ListingAlertType.BuyBoxLost);
    }

    [Fact]
    public async Task ProductionDemo_AllowsReadsButRejectsBothWriteEndpoints()
    {
        using var productionFactory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.UseSetting("ConnectionStrings:Postgres", fixture.Postgres.GetConnectionString());
                builder.UseSetting("Mongo:ConnectionString", fixture.Mongo.GetConnectionString());
                builder.UseSetting("Mongo:DatabaseName", "restock_radar_test");
                builder.UseSetting("AutoMigrateAndSeed", "false");
            });
        using var client = productionFactory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/dashboard")).StatusCode);

        var inventoryResponse = await client.PostAsJsonAsync(
            "/api/skus/HV-BOWL-LG/inventory-adjustments",
            new AdjustInventoryRequest(DeltaUnits: 1, Reason: "Public demo write attempt"));
        Assert.Equal(HttpStatusCode.Forbidden, inventoryResponse.StatusCode);

        var snapshotResponse = await client.PostAsJsonAsync(
            "/api/skus/HV-BOWL-LG/snapshots",
            new CreateListingSnapshotRequest(
                Channel: "Amazon US",
                PriceUsd: 19.99m,
                Rating: 4.8m,
                ReviewCount: 100,
                BuyBoxOwned: true,
                BsrRank: 100,
                Attributes: null));
        Assert.Equal(HttpStatusCode.Forbidden, snapshotResponse.StatusCode);
    }
}
