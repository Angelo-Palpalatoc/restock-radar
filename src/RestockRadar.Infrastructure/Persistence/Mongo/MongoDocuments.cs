using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace RestockRadar.Infrastructure.Persistence.Mongo;

public sealed class MongoOptions
{
    public const string SectionName = "Mongo";
    public string ConnectionString { get; set; } = "mongodb://radar:radar_dev_password@localhost:27017/?authSource=admin";
    public string DatabaseName { get; set; } = "restock_radar";
}

public sealed class ListingSnapshotDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string SkuCode { get; set; } = string.Empty;
    public string Channel { get; set; } = "Amazon US";
    public DateTime CapturedAtUtc { get; set; }
    public decimal PriceUsd { get; set; }
    public decimal Rating { get; set; }
    public int ReviewCount { get; set; }
    public bool BuyBoxOwned { get; set; }
    public int? BsrRank { get; set; }
    public Dictionary<string, string> Attributes { get; init; } = new(StringComparer.Ordinal);
}

public sealed class ProductReviewDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string SkuCode { get; set; } = string.Empty;
    public string Channel { get; set; } = "Amazon US";
    public int Rating { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool VerifiedPurchase { get; set; } = true;
    public DateTime ReviewedAtUtc { get; set; }
    public Dictionary<string, string> ChannelMetadata { get; init; } = new(StringComparer.Ordinal);
}
