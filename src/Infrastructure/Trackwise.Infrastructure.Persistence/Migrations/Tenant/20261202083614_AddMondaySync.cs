using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Trackwise.Infrastructure.Persistence.Migrations.Tenant
{
    /// <inheritdoc />
    public partial class AddMondaySync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "monday_board_syncs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    board_id = table.Column<long>(type: "bigint", nullable: false),
                    activity_cursor = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_synced_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_monday_board_syncs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "monday_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    board_id = table.Column<long>(type: "bigint", nullable: false),
                    item_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    group_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    status = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    status_since = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    values_json = table.Column<string>(type: "jsonb", nullable: false),
                    account_item_id = table.Column<long>(type: "bigint", nullable: true),
                    inquiry_item_id = table.Column<long>(type: "bigint", nullable: true),
                    quotation_item_id = table.Column<long>(type: "bigint", nullable: true),
                    tariff_item_id = table.Column<long>(type: "bigint", nullable: true),
                    date = table.Column<DateOnly>(type: "date", nullable: true),
                    service = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    subitem_count = table.Column<int>(type: "integer", nullable: false),
                    reference_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    monday_created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    monday_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_removed = table.Column<bool>(type: "boolean", nullable: false),
                    last_synced_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    sync_problem = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_monday_items", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "monday_status_changes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    monday_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<long>(type: "bigint", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    from_status = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    to_status = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    changed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    changed_by = table.Column<long>(type: "bigint", nullable: true),
                    source = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_monday_status_changes", x => x.id);
                    table.ForeignKey(
                        name: "fk_monday_status_changes_monday_items_monday_item_id",
                        column: x => x.monday_item_id,
                        principalTable: "monday_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_monday_board_syncs_board_id",
                table: "monday_board_syncs",
                column: "board_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_monday_items_item_id",
                table: "monday_items",
                column: "item_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_monday_items_kind_date",
                table: "monday_items",
                columns: new[] { "kind", "date" });

            migrationBuilder.CreateIndex(
                name: "ix_monday_status_changes_kind_changed_at",
                table: "monday_status_changes",
                columns: new[] { "kind", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_monday_status_changes_monday_item_id_changed_at",
                table: "monday_status_changes",
                columns: new[] { "monday_item_id", "changed_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "monday_board_syncs");

            migrationBuilder.DropTable(
                name: "monday_status_changes");

            migrationBuilder.DropTable(
                name: "monday_items");
        }
    }
}
