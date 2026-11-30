using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using RestockRadar.Domain.Reviews;
using RestockRadar.Infrastructure.Persistence.Mongo;
using RestockRadar.Infrastructure.Persistence.Postgres;
using RestockRadar.Infrastructure.Seeding;
using RestockRadar.Infrastructure.Services;

namespace RestockRadar.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRestockRadarInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var postgresConnection = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres must be configured.");

        services.AddDbContext<RestockRadarDbContext>(options =>
            options.UseNpgsql(postgresConnection));

        var mongoSection = configuration.GetSection(MongoOptions.SectionName);
        var mongoConnection = mongoSection["ConnectionString"];
        if (string.IsNullOrWhiteSpace(mongoConnection))
        {
            throw new InvalidOperationException("Mongo:ConnectionString must be configured.");
        }

        services.Configure<MongoOptions>(opts =>
        {
            opts.ConnectionString = mongoConnection;
            var dbName = mongoSection["DatabaseName"];
            if (!string.IsNullOrWhiteSpace(dbName)) opts.DatabaseName = dbName;
        });
        services.AddSingleton<IMongoClient>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<MongoOptions>>().Value;
            return new MongoClient(opts.ConnectionString);
        });

        services.AddScoped<IMarketplaceSnapshotStore, MongoMarketplaceStore>();
        services.AddSingleton<IReviewThemeAnalyzer, DeterministicReviewThemeAnalyzer>();
        services.AddScoped<DemoDataSeeder>();
        services.AddScoped<IOperationsService, OperationsService>();

        return services;
    }
}
