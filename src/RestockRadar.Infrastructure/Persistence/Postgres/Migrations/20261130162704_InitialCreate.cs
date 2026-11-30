using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace RestockRadar.Infrastructure.Persistence.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "skus",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sku_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    primary_channel = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    unit_cost_usd = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    on_hand_units = table.Column<int>(type: "integer", nullable: false),
                    inbound_units = table.Column<int>(type: "integer", nullable: false),
                    lead_time_days = table.Column<int>(type: "integer", nullable: false),
                    safety_stock_days = table.Column<int>(type: "integer", nullable: false),
                    target_cover_days = table.Column<int>(type: "integer", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_skus", x => x.id);
                    table.CheckConstraint("ck_skus_inbound_non_negative", "inbound_units >= 0");
                    table.CheckConstraint("ck_skus_lead_time_non_negative", "lead_time_days >= 0");
                    table.CheckConstraint("ck_skus_on_hand_non_negative", "on_hand_units >= 0");
                    table.CheckConstraint("ck_skus_safety_stock_non_negative", "safety_stock_days >= 0");
                });

            migrationBuilder.CreateTable(
                name: "daily_sales",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    sku_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sale_date = table.Column<DateOnly>(type: "date", nullable: false),
                    units_sold = table.Column<int>(type: "integer", nullable: false),
                    revenue_usd = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_sales", x => x.id);
                    table.CheckConstraint("ck_daily_sales_revenue_non_negative", "revenue_usd >= 0");
                    table.CheckConstraint("ck_daily_sales_units_non_negative", "units_sold >= 0");
                    table.ForeignKey(
                        name: "FK_daily_sales_skus_sku_id",
                        column: x => x.sku_id,
                        principalTable: "skus",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "inventory_adjustments",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    sku_id = table.Column<Guid>(type: "uuid", nullable: false),
                    delta_units = table.Column<int>(type: "integer", nullable: false),
                    previous_on_hand = table.Column<int>(type: "integer", nullable: false),
                    new_on_hand = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_adjustments", x => x.id);
                    table.ForeignKey(
                        name: "FK_inventory_adjustments_skus_sku_id",
                        column: x => x.sku_id,
                        principalTable: "skus",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_daily_sales_sku_id_sale_date",
                table: "daily_sales",
                columns: new[] { "sku_id", "sale_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inventory_adjustments_sku_id_created_at",
                table: "inventory_adjustments",
                columns: new[] { "sku_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_skus_sku_code",
                table: "skus",
                column: "sku_code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_sales");

            migrationBuilder.DropTable(
                name: "inventory_adjustments");

            migrationBuilder.DropTable(
                name: "skus");
        }
    }
}
