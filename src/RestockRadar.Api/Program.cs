using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RestockRadar.Api.Contracts;
using RestockRadar.Infrastructure;
using RestockRadar.Infrastructure.Persistence.Mongo;
using RestockRadar.Infrastructure.Persistence.Postgres;
using RestockRadar.Infrastructure.Seeding;
using RestockRadar.Infrastructure.Services;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture));

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Restock Radar API",
        Version = "v1",
        Description = "Omnichannel e-commerce inventory forecasting, listing regression detection, and review complaint radar."
    });
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddRestockRadarInfrastructure(builder.Configuration);

var postgresConnection = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("ConnectionStrings:Postgres must be configured.");
var mongoOptions = builder.Configuration.GetSection(MongoOptions.SectionName).Get<MongoOptions>() ?? new MongoOptions();

builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy("API process running"), tags: ["live"])
    .AddNpgSql(postgresConnection, name: "postgres", tags: ["ready"])
    .AddMongoDb(mongoOptions.ConnectionString, mongoDatabaseName: mongoOptions.DatabaseName, name: "mongodb", tags: ["ready"]);

var allowedOriginsRaw = builder.Configuration["Cors:AllowedOrigins"] ?? "http://localhost:5173";
var allowedOrigins = allowedOriginsRaw
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseSerilogRequestLogging();
app.UseCors("Frontend");

if (app.Environment.IsDevelopment() || app.Configuration.GetValue("EnableSwagger", true))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Apply migrations and idempotently seed demo catalog on startup unless explicitly disabled.
if (app.Configuration.GetValue("AutoMigrateAndSeed", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<RestockRadarDbContext>();
    await db.Database.MigrateAsync();

    var seeder = scope.ServiceProvider.GetRequiredService<DemoDataSeeder>();
    await seeder.SeedIfEmptyAsync();
}

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live"),
    ResponseWriter = WriteHealthJsonAsync
});

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = WriteHealthJsonAsync
});

var api = app.MapGroup("/api").WithOpenApi();

api.MapGet("/dashboard", async (int? windowDays, IOperationsService ops, CancellationToken ct) =>
{
    var days = windowDays ?? 14;
    if (days < 1 || days > 90)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["windowDays"] = ["windowDays must be between 1 and 90."]
        });
    }

    var summary = await ops.GetDashboardAsync(days, ct);
    return Results.Ok(summary);
})
.WithName("GetDashboard")
.WithTags("Operations")
.Produces<DashboardSummaryDto>(StatusCodes.Status200OK)
.ProducesValidationProblem();

api.MapGet("/skus/{skuCode}", async (string skuCode, int? windowDays, IOperationsService ops, CancellationToken ct) =>
{
    var days = windowDays ?? 14;
    if (days < 1 || days > 90)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["windowDays"] = ["windowDays must be between 1 and 90."]
        });
    }

    var detail = await ops.GetSkuDetailAsync(skuCode, days, ct);
    return detail is null ? Results.NotFound(new { error = $"SKU '{skuCode}' was not found." }) : Results.Ok(detail);
})
.WithName("GetSkuDetail")
.WithTags("SKUs")
.Produces<SkuDetailDto>(StatusCodes.Status200OK)
.Produces(StatusCodes.Status404NotFound);

api.MapPost("/skus/{skuCode}/inventory-adjustments", async (
    string skuCode,
    AdjustInventoryRequest request,
    IOperationsService ops,
    CancellationToken ct) =>
{
    if (request.DeltaUnits == 0)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["deltaUnits"] = ["Delta units must be non-zero."]
        });
    }

    if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["reason"] = ["A reason of at least 3 characters is required."]
        });
    }

    try
    {
        var updated = await ops.AdjustInventoryAsync(skuCode, request.DeltaUnits, request.Reason, request.WindowDays, ct);
        return updated is null
            ? Results.NotFound(new { error = $"SKU '{skuCode}' was not found." })
            : Results.Ok(updated);
    }
    catch (InvalidOperationException ex)
    {
        return Results.Problem(
            title: "Invalid inventory adjustment",
            detail: ex.Message,
            statusCode: StatusCodes.Status400BadRequest);
    }
})
.WithName("AdjustSkuInventory")
.WithTags("SKUs")
.Produces<SkuOverviewDto>(StatusCodes.Status200OK)
.Produces(StatusCodes.Status404NotFound)
.ProducesProblem(StatusCodes.Status400BadRequest);

api.MapPost("/skus/{skuCode}/snapshots", async (
    string skuCode,
    CreateListingSnapshotRequest request,
    IOperationsService ops,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Channel))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["channel"] = ["Channel is required."]
        });
    }

    if (request.PriceUsd <= 0m || request.Rating < 1.0m || request.Rating > 5.0m || request.ReviewCount < 0)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["snapshot"] = ["Price must be > 0, rating between 1.0 and 5.0, and reviewCount >= 0."]
        });
    }

    var input = new CreateSnapshotInput(
        request.Channel,
        request.PriceUsd,
        request.Rating,
        request.ReviewCount,
        request.BuyBoxOwned,
        request.BsrRank,
        request.Attributes);

    var result = await ops.IngestSnapshotAsync(skuCode, input, ct);
    return result is null
        ? Results.NotFound(new { error = $"SKU '{skuCode}' was not found." })
        : Results.Created($"/api/skus/{skuCode}", result);
})
.WithName("IngestListingSnapshot")
.WithTags("Listings")
.Produces<IngestSnapshotResultDto>(StatusCodes.Status201Created)
.Produces(StatusCodes.Status404NotFound)
.ProducesValidationProblem();

await app.RunAsync();

static Task WriteHealthJsonAsync(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json; charset=utf-8";

    var payload = new
    {
        status = report.Status.ToString(),
        totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
        checks = report.Entries.Select(entry => new
        {
            name = entry.Key,
            status = entry.Value.Status.ToString(),
            durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds, 1),
            description = entry.Value.Description
        })
    };

    return context.Response.WriteAsync(JsonSerializer.Serialize(payload));
}

public partial class Program;
