using Microsoft.EntityFrameworkCore;

namespace RestockRadar.Infrastructure.Persistence.Postgres;

public sealed class RestockRadarDbContext(DbContextOptions<RestockRadarDbContext> options) : DbContext(options)
{
    public DbSet<SkuEntity> Skus => Set<SkuEntity>();
    public DbSet<DailySaleEntity> DailySales => Set<DailySaleEntity>();
    public DbSet<InventoryAdjustmentEntity> InventoryAdjustments => Set<InventoryAdjustmentEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<SkuEntity>(entity =>
        {
            entity.ToTable("skus", table =>
            {
                table.HasCheckConstraint("ck_skus_on_hand_non_negative", "on_hand_units >= 0");
                table.HasCheckConstraint("ck_skus_inbound_non_negative", "inbound_units >= 0");
                table.HasCheckConstraint("ck_skus_lead_time_non_negative", "lead_time_days >= 0");
                table.HasCheckConstraint("ck_skus_safety_stock_non_negative", "safety_stock_days >= 0");
            });

            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.SkuCode).HasColumnName("sku_code").HasMaxLength(32).IsRequired();
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
            entity.Property(e => e.Category).HasColumnName("category").HasMaxLength(64).IsRequired();
            entity.Property(e => e.PrimaryChannel).HasColumnName("primary_channel").HasMaxLength(40).IsRequired();
            entity.Property(e => e.UnitCostUsd).HasColumnName("unit_cost_usd").HasPrecision(10, 2);
            entity.Property(e => e.OnHandUnits).HasColumnName("on_hand_units");
            entity.Property(e => e.InboundUnits).HasColumnName("inbound_units");
            entity.Property(e => e.LeadTimeDays).HasColumnName("lead_time_days");
            entity.Property(e => e.SafetyStockDays).HasColumnName("safety_stock_days");
            entity.Property(e => e.TargetCoverDays).HasColumnName("target_cover_days");
            entity.Property(e => e.UpdatedAtUtc).HasColumnName("updated_at_utc");

            entity.HasIndex(e => e.SkuCode).IsUnique().HasDatabaseName("ux_skus_sku_code");
        });

        modelBuilder.Entity<DailySaleEntity>(entity =>
        {
            entity.ToTable("daily_sales", table =>
            {
                table.HasCheckConstraint("ck_daily_sales_units_non_negative", "units_sold >= 0");
                table.HasCheckConstraint("ck_daily_sales_revenue_non_negative", "revenue_usd >= 0");
            });

            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();
            entity.Property(e => e.SkuId).HasColumnName("sku_id");
            entity.Property(e => e.SaleDate).HasColumnName("sale_date");
            entity.Property(e => e.UnitsSold).HasColumnName("units_sold");
            entity.Property(e => e.RevenueUsd).HasColumnName("revenue_usd").HasPrecision(12, 2);

            entity.HasOne(e => e.Sku)
                .WithMany(s => s.DailySales)
                .HasForeignKey(e => e.SkuId)
                .OnDelete(DeleteBehavior.Cascade);

            // Composite unique index supports idempotent daily ingestion and index-only trailing-window scans.
            entity.HasIndex(e => new { e.SkuId, e.SaleDate })
                .IsUnique()
                .HasDatabaseName("ux_daily_sales_sku_id_sale_date");
        });

        modelBuilder.Entity<InventoryAdjustmentEntity>(entity =>
        {
            entity.ToTable("inventory_adjustments");

            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();
            entity.Property(e => e.SkuId).HasColumnName("sku_id");
            entity.Property(e => e.DeltaUnits).HasColumnName("delta_units");
            entity.Property(e => e.PreviousOnHand).HasColumnName("previous_on_hand");
            entity.Property(e => e.NewOnHand).HasColumnName("new_on_hand");
            entity.Property(e => e.Reason).HasColumnName("reason").HasMaxLength(200).IsRequired();
            entity.Property(e => e.CreatedAtUtc).HasColumnName("created_at_utc");

            entity.HasOne(e => e.Sku)
                .WithMany(s => s.InventoryAdjustments)
                .HasForeignKey(e => e.SkuId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => new { e.SkuId, e.CreatedAtUtc })
                .HasDatabaseName("ix_inventory_adjustments_sku_id_created_at");
        });
    }
}
