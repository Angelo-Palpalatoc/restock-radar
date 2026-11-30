using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace RestockRadar.Infrastructure.Persistence.Mongo;

public interface IMarketplaceSnapshotStore
{
    Task EnsureIndexesAsync(CancellationToken cancellationToken = default);
    Task<bool> HasSnapshotsAsync(CancellationToken cancellationToken = default);
    Task<bool> HasReviewsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ListingSnapshotDocument>> GetAllSnapshotsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ListingSnapshotDocument>> GetSnapshotsForSkuAsync(string skuCode, int limit = 20, CancellationToken cancellationToken = default);
    Task<ListingSnapshotDocument?> GetLatestSnapshotForChannelAsync(string skuCode, string channel, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductReviewDocument>> GetAllReviewsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductReviewDocument>> GetReviewsForSkuAsync(string skuCode, CancellationToken cancellationToken = default);
    Task InsertSnapshotsAsync(IEnumerable<ListingSnapshotDocument> snapshots, CancellationToken cancellationToken = default);
    Task InsertReviewsAsync(IEnumerable<ProductReviewDocument> reviews, CancellationToken cancellationToken = default);
    Task InsertSnapshotAsync(ListingSnapshotDocument snapshot, CancellationToken cancellationToken = default);
}

public sealed class MongoMarketplaceStore : IMarketplaceSnapshotStore
{
    private readonly IMongoCollection<ListingSnapshotDocument> _snapshots;
    private readonly IMongoCollection<ProductReviewDocument> _reviews;

    public MongoMarketplaceStore(IMongoClient client, IOptions<MongoOptions> options)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(options);

        var database = client.GetDatabase(options.Value.DatabaseName);
        _snapshots = database.GetCollection<ListingSnapshotDocument>("listing_snapshots");
        _reviews = database.GetCollection<ProductReviewDocument>("product_reviews");
    }

    public async Task EnsureIndexesAsync(CancellationToken cancellationToken = default)
    {
        var snapshotLookupIndex = new CreateIndexModel<ListingSnapshotDocument>(
            Builders<ListingSnapshotDocument>.IndexKeys
                .Ascending(d => d.SkuCode)
                .Ascending(d => d.Channel)
                .Descending(d => d.CapturedAtUtc),
            new CreateIndexOptions { Name = "ix_snapshots_sku_channel_captured_desc" });

        // Retain raw listing snapshots for 180 days automatically to avoid unbounded collection growth.
        var snapshotTtlIndex = new CreateIndexModel<ListingSnapshotDocument>(
            Builders<ListingSnapshotDocument>.IndexKeys.Ascending(d => d.CapturedAtUtc),
            new CreateIndexOptions
            {
                Name = "ix_snapshots_ttl_180d",
                ExpireAfter = TimeSpan.FromDays(180)
            });

        await _snapshots.Indexes.CreateManyAsync([snapshotLookupIndex, snapshotTtlIndex], cancellationToken);

        var reviewLookupIndex = new CreateIndexModel<ProductReviewDocument>(
            Builders<ProductReviewDocument>.IndexKeys
                .Ascending(d => d.SkuCode)
                .Ascending(d => d.Rating)
                .Descending(d => d.ReviewedAtUtc),
            new CreateIndexOptions { Name = "ix_reviews_sku_rating_date_desc" });

        await _reviews.Indexes.CreateOneAsync(reviewLookupIndex, cancellationToken: cancellationToken);
    }

    public async Task<bool> HasSnapshotsAsync(CancellationToken cancellationToken = default)
    {
        var count = await _snapshots.CountDocumentsAsync(FilterDefinition<ListingSnapshotDocument>.Empty, new CountOptions { Limit = 1 }, cancellationToken);
        return count > 0;
    }

    public async Task<bool> HasReviewsAsync(CancellationToken cancellationToken = default)
    {
        var count = await _reviews.CountDocumentsAsync(FilterDefinition<ProductReviewDocument>.Empty, new CountOptions { Limit = 1 }, cancellationToken);
        return count > 0;
    }

    public async Task<IReadOnlyList<ListingSnapshotDocument>> GetAllSnapshotsAsync(CancellationToken cancellationToken = default)
    {
        return await _snapshots
            .Find(FilterDefinition<ListingSnapshotDocument>.Empty)
            .SortByDescending(d => d.CapturedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ListingSnapshotDocument>> GetSnapshotsForSkuAsync(string skuCode, int limit = 20, CancellationToken cancellationToken = default)
    {
        return await _snapshots
            .Find(d => d.SkuCode == skuCode)
            .SortByDescending(d => d.CapturedAtUtc)
            .Limit(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<ListingSnapshotDocument?> GetLatestSnapshotForChannelAsync(string skuCode, string channel, CancellationToken cancellationToken = default)
    {
        // Uses compound index { SkuCode: 1, Channel: 1, CapturedAtUtc: -1 } directly.
        return await _snapshots
            .Find(d => d.SkuCode == skuCode && d.Channel == channel)
            .SortByDescending(d => d.CapturedAtUtc)
            .Limit(1)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductReviewDocument>> GetAllReviewsAsync(CancellationToken cancellationToken = default)
    {
        return await _reviews
            .Find(FilterDefinition<ProductReviewDocument>.Empty)
            .SortByDescending(d => d.ReviewedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductReviewDocument>> GetReviewsForSkuAsync(string skuCode, CancellationToken cancellationToken = default)
    {
        return await _reviews
            .Find(d => d.SkuCode == skuCode)
            .SortByDescending(d => d.ReviewedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task InsertSnapshotsAsync(IEnumerable<ListingSnapshotDocument> snapshots, CancellationToken cancellationToken = default)
    {
        var list = snapshots.ToList();
        if (list.Count == 0) return;
        await _snapshots.InsertManyAsync(list, cancellationToken: cancellationToken);
    }

    public async Task InsertReviewsAsync(IEnumerable<ProductReviewDocument> reviews, CancellationToken cancellationToken = default)
    {
        var list = reviews.ToList();
        if (list.Count == 0) return;
        await _reviews.InsertManyAsync(list, cancellationToken: cancellationToken);
    }

    public async Task InsertSnapshotAsync(ListingSnapshotDocument snapshot, CancellationToken cancellationToken = default)
    {
        await _snapshots.InsertOneAsync(snapshot, cancellationToken: cancellationToken);
    }
}
