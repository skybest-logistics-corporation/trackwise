using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Trackwise.Infrastructure.Persistence.Migrations.Tenant
{
    /// <inheritdoc />
    public partial class AddCarrierAndTariffDirectionSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tariffs_name_mode_service_level_customer_id_is_active",
                table: "tariffs");

            migrationBuilder.AlterColumn<string>(
                name: "contract_ref",
                table: "tariffs",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "auto_sync_with_source",
                table: "tariffs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "direction",
                table: "tariffs",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<decimal>(
                name: "rate_after_free_days",
                table: "tariff_rates",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "percentage",
                table: "tariff_rates",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "estimated_buying_amount",
                table: "tariff_rates",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "buying_rate_after_free_days",
                table: "tariff_rates",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "base_amount",
                table: "tariff_rates",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AddColumn<bool>(
                name: "auto_sync_with_source",
                table: "tariff_rates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_synced_at",
                table: "tariff_rates",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "markup_type",
                table: "tariff_rates",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "markup_value",
                table: "tariff_rates",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "source_tariff_rate_id",
                table: "tariff_rates",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "carriers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    scac_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    iata_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    account_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    contact_email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    contact_phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_carriers", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tariffs_carrier_id",
                table: "tariffs",
                column: "carrier_id");

            migrationBuilder.CreateIndex(
                name: "ix_tariff_rates_source_tariff_rate_id",
                table: "tariff_rates",
                column: "source_tariff_rate_id",
                filter: "source_tariff_rate_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_tariff_rates_tariff_rates_source_tariff_rate_id",
                table: "tariff_rates",
                column: "source_tariff_rate_id",
                principalTable: "tariff_rates",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_tariffs_carriers_carrier_id",
                table: "tariffs",
                column: "carrier_id",
                principalTable: "carriers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_tariff_rates_tariff_rates_source_tariff_rate_id",
                table: "tariff_rates");

            migrationBuilder.DropForeignKey(
                name: "fk_tariffs_carriers_carrier_id",
                table: "tariffs");

            migrationBuilder.DropTable(
                name: "carriers");

            migrationBuilder.DropIndex(
                name: "ix_tariffs_carrier_id",
                table: "tariffs");

            migrationBuilder.DropIndex(
                name: "ix_tariff_rates_source_tariff_rate_id",
                table: "tariff_rates");

            migrationBuilder.DropColumn(
                name: "auto_sync_with_source",
                table: "tariffs");

            migrationBuilder.DropColumn(
                name: "direction",
                table: "tariffs");

            migrationBuilder.DropColumn(
                name: "auto_sync_with_source",
                table: "tariff_rates");

            migrationBuilder.DropColumn(
                name: "last_synced_at",
                table: "tariff_rates");

            migrationBuilder.DropColumn(
                name: "markup_type",
                table: "tariff_rates");

            migrationBuilder.DropColumn(
                name: "markup_value",
                table: "tariff_rates");

            migrationBuilder.DropColumn(
                name: "source_tariff_rate_id",
                table: "tariff_rates");

            migrationBuilder.AlterColumn<string>(
                name: "contract_ref",
                table: "tariffs",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "rate_after_free_days",
                table: "tariff_rates",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "percentage",
                table: "tariff_rates",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "estimated_buying_amount",
                table: "tariff_rates",
                type: "numeric",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "buying_rate_after_free_days",
                table: "tariff_rates",
                type: "numeric",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "base_amount",
                table: "tariff_rates",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,4)",
                oldPrecision: 18,
                oldScale: 4);

            migrationBuilder.CreateIndex(
                name: "ix_tariffs_name_mode_service_level_customer_id_is_active",
                table: "tariffs",
                columns: new[] { "name", "mode", "service_level", "customer_id", "is_active" },
                unique: true);
        }
    }
}
