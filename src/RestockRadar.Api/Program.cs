using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RestockRadar.Api.Contracts;
using RestockRadar.Infrastructure;
using RestockRadar.Infrastructure.Persistence.Mongo;
using RestockRadar.Infrastructure.Persistence.Postgres;
using RestockRadar.Infrastructure.Seeding;
using RestockRadar.Infrastructure.Services;
using Serilog;
using Serilog.Formatting.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(new JsonFormatter(renderMessage: true)));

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

var postgresConnection = builder.Configuration.GetConnectionString("Postgres");
if (string.IsNullOrWhiteSpace(postgresConnection))
{
    throw new InvalidOperationException("ConnectionStrings:Postgres must be configured.");
}

var mongoOptions = builder.Configuration.GetSection(MongoOptions.SectionName).Get<MongoOptions>() ?? new MongoOptions();
if (string.IsNullOrWhiteSpace(mongoOptions.ConnectionString))
{
    throw new InvalidOperationException("Mongo:ConnectionString must be configured.");
}

builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy("API process running"), tags: ["live"])
    .AddNpgSql(postgresConnection, name: "postgres", tags: ["ready"])
    .AddMongoDb(mongoOptions.ConnectionString, mongoDatabaseName: mongoOptions.DatabaseName, name: "mongodb", tags: ["ready"]);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("writes", limiter =>
    {
        limiter.PermitLimit = 60;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
});

var allowedOriginsRaw = builder.Configuration["Cors:AllowedOrigins"] ?? "http://localhost:5173";
var allowedOrigins = allowedOriginsRaw
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .WithMethods("GET", "POST", "OPTIONS")
            .WithHeaders("Content-Type", "Accept");
    });
});

var app = builder.Build();
var writesEnabled = app.Environment.IsDevelopment();

app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    await next();
});
app.UseSerilogRequestLogging();
app.UseCors("Frontend");
app.UseRateLimiter();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue("EnableSwagger", false))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Always guarantee MongoDB lookup & 180-day TTL indexes exist even when demo seeding is disabled.
using (var scope = app.Services.CreateScope())
{
    var mongoStore = scope.ServiceProvider.GetRequiredService<IMarketplaceSnapshotStore>();
    await mongoStore.EnsureIndexesAsync();

    if (app.Configuration.GetValue("AutoMigrateAndSeed", false))
    {
        var db = scope.ServiceProvider.GetRequiredService<RestockRadarDbContext>();
        await db.Database.MigrateAsync();

        var seeder = scope.ServiceProvider.GetRequiredService<DemoDataSeeder>();
        await seeder.SeedIfEmptyAsync();
    }
}

var exposeHealthDescriptions = app.Environment.IsDevelopment();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live"),
    ResponseWriter = (ctx, report) => WriteHealthJsonAsync(ctx, report, exposeHealthDescriptions)
});

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (ctx, report) => WriteHealthJsonAsync(ctx, report, exposeHealthDescriptions)
});

app.MapHealthChecks("/api/status", new HealthCheckOptions
{
    ResponseWriter = (ctx, report) => WriteHealthJsonAsync(ctx, report, exposeHealthDescriptions)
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
    return detail is null
        ? Results.Problem(title: "SKU not found", detail: $"SKU '{skuCode}' was not found.", statusCode: StatusCodes.Status404NotFound)
        : Results.Ok(detail);
})
.WithName("GetSkuDetail")
.WithTags("SKUs")
.Produces<SkuDetailDto>(StatusCodes.Status200OK)
.ProducesProblem(StatusCodes.Status404NotFound);

api.MapPost("/skus/{skuCode}/inventory-adjustments", async (
    string skuCode,
    AdjustInventoryRequest request,
    IOperationsService ops,
    CancellationToken ct) =>
{
    if (!writesEnabled)
        return Results.Problem(title: "Read-only demo", detail: "Inventory adjustments are disabled in the public demo.", statusCode: StatusCodes.Status403Forbidden);

    var trimmedReason = request.Reason?.Trim() ?? string.Empty;
    var normalizedRequest = request with { Reason = trimmedReason };
    var errors = ValidateModel(normalizedRequest);
    if (normalizedRequest.DeltaUnits == 0)
    {
        errors["deltaUnits"] = ["Delta units must be non-zero."];
    }

    if (errors.Count > 0)
    {
        return Results.ValidationProblem(errors);
    }

    try
    {
        var updated = await ops.AdjustInventoryAsync(skuCode, normalizedRequest.DeltaUnits, normalizedRequest.Reason, normalizedRequest.WindowDays, ct);
        return updated is null
            ? Results.Problem(title: "SKU not found", detail: $"SKU '{skuCode}' was not found.", statusCode: StatusCodes.Status404NotFound)
            : Results.Ok(updated);
    }
    catch (InventoryAdjustmentException ex)
    {
        return Results.Problem(
            title: "Invalid inventory adjustment",
            detail: ex.Message,
            statusCode: StatusCodes.Status400BadRequest);
    }
})
.RequireRateLimiting("writes")
.WithName("AdjustSkuInventory")
.WithTags("SKUs")
.Produces<SkuOverviewDto>(StatusCodes.Status200OK)
.ProducesProblem(StatusCodes.Status404NotFound)
.ProducesProblem(StatusCodes.Status400BadRequest);

api.MapPost("/skus/{skuCode}/snapshots", async (
    string skuCode,
    CreateListingSnapshotRequest request,
    IOperationsService ops,
    CancellationToken ct) =>
{
    if (!writesEnabled)
        return Results.Problem(title: "Read-only demo", detail: "Snapshot ingestion is disabled in the public demo.", statusCode: StatusCodes.Status403Forbidden);

    var normalizedRequest = request with { Channel = request.Channel?.Trim() ?? string.Empty };
    var errors = ValidateModel(normalizedRequest);

    if (normalizedRequest.Attributes is not null)
    {
        if (normalizedRequest.Attributes.Count > 20)
        {
            errors["attributes"] = ["Attributes may contain at most 20 entries."];
        }
        else if (normalizedRequest.Attributes.Any(kvp =>
            string.IsNullOrWhiteSpace(kvp.Key) || kvp.Key.Length > 64 || (kvp.Value?.Length ?? 0) > 256))
        {
            errors["attributes"] = ["Attribute keys must be 1-64 characters and values at most 256 characters."];
        }
    }

    if (errors.Count > 0)
    {
        return Results.ValidationProblem(errors);
    }

    var input = new CreateSnapshotInput(
        normalizedRequest.Channel,
        normalizedRequest.PriceUsd,
        normalizedRequest.Rating,
        normalizedRequest.ReviewCount,
        normalizedRequest.BuyBoxOwned,
        normalizedRequest.BsrRank,
        normalizedRequest.Attributes);

    var result = await ops.IngestSnapshotAsync(skuCode, input, ct);
    return result is null
        ? Results.Problem(title: "SKU not found", detail: $"SKU '{skuCode}' was not found.", statusCode: StatusCodes.Status404NotFound)
        : Results.Created($"/api/skus/{Uri.EscapeDataString(result.Snapshot.SkuCode)}", result);
})
.RequireRateLimiting("writes")
.WithName("IngestListingSnapshot")
.WithTags("Listings")
.Produces<IngestSnapshotResultDto>(StatusCodes.Status201Created)
.ProducesProblem(StatusCodes.Status404NotFound)
.ProducesValidationProblem();

await app.RunAsync();

static Dictionary<string, string[]> ValidateModel<T>(T model) where T : notnull
{
    var results = new List<ValidationResult>();
    var context = new ValidationContext(model);
    if (Validator.TryValidateObject(model, context, results, validateAllProperties: true))
    {
        return new Dictionary<string, string[]>(StringComparer.Ordinal);
    }

    return results
        .SelectMany(r => (r.MemberNames.Any() ? r.MemberNames : ["request"])
            .Select(member => (Member: member, Error: r.ErrorMessage ?? "Invalid value.")))
        .GroupBy(x => x.Member, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.Select(x => x.Error).ToArray(), StringComparer.OrdinalIgnoreCase);
}

static Task WriteHealthJsonAsync(HttpContext context, HealthReport report, bool exposeDescriptions)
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
            description = exposeDescriptions ? entry.Value.Description : null
        })
    };

    return context.Response.WriteAsync(JsonSerializer.Serialize(payload));
}

public partial class Program;
