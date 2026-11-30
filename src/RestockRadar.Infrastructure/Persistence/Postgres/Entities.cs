namespace RestockRadar.Infrastructure.Persistence.Postgres;

public sealed class SkuEntity
{
    public Guid Id { get; set; }
    public string SkuCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string PrimaryChannel { get; set; } = "Amazon US";
    public decimal UnitCostUsd { get; set; }
    public int OnHandUnits { get; set; }
    public int InboundUnits { get; set; }
    public int LeadTimeDays { get; set; }
    public int SafetyStockDays { get; set; }
    public int TargetCoverDays { get; set; } = 30;
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<DailySaleEntity> DailySales { get; } = [];
    public ICollection<InventoryAdjustmentEntity> InventoryAdjustments { get; } = [];
}

public sealed class DailySaleEntity
{
    public long Id { get; set; }
    public Guid SkuId { get; set; }
    public DateOnly SaleDate { get; set; }
    public int UnitsSold { get; set; }
    public decimal RevenueUsd { get; set; }

    public SkuEntity Sku { get; set; } = null!;
}

public sealed class InventoryAdjustmentEntity
{
    public long Id { get; set; }
    public Guid SkuId { get; set; }
    public int DeltaUnits { get; set; }
    public int PreviousOnHand { get; set; }
    public int NewOnHand { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }

    public SkuEntity Sku { get; set; } = null!;
}
