using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Trackwise.Infrastructure.Persistence.Migrations.Tenant
{
    /// <inheritdoc />
    public partial class AddedServiceScopeInQuotationAndBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "delivery_location_id",
                table: "quotations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "pickup_location_id",
                table: "quotations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "service_scope",
                table: "quotations",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "delivery_location_id",
                table: "bookings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "pickup_location_id",
                table: "bookings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "requested_delivery_at",
                table: "bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "requested_pickup_at",
                table: "bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "service_scope",
                table: "bookings",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_quotations_delivery_location_id",
                table: "quotations",
                column: "delivery_location_id");

            migrationBuilder.CreateIndex(
                name: "ix_quotations_pickup_location_id",
                table: "quotations",
                column: "pickup_location_id");

            migrationBuilder.CreateIndex(
                name: "ix_bookings_delivery_location_id",
                table: "bookings",
                column: "delivery_location_id");

            migrationBuilder.CreateIndex(
                name: "ix_bookings_pickup_location_id",
                table: "bookings",
                column: "pickup_location_id");

            migrationBuilder.AddForeignKey(
                name: "fk_bookings_location_delivery_location_id",
                table: "bookings",
                column: "delivery_location_id",
                principalTable: "locations",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_bookings_location_pickup_location_id",
                table: "bookings",
                column: "pickup_location_id",
                principalTable: "locations",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_quotations_location_delivery_location_id",
                table: "quotations",
                column: "delivery_location_id",
                principalTable: "locations",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_quotations_location_pickup_location_id",
                table: "quotations",
                column: "pickup_location_id",
                principalTable: "locations",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_bookings_location_delivery_location_id",
                table: "bookings");

            migrationBuilder.DropForeignKey(
                name: "fk_bookings_location_pickup_location_id",
                table: "bookings");

            migrationBuilder.DropForeignKey(
                name: "fk_quotations_location_delivery_location_id",
                table: "quotations");

            migrationBuilder.DropForeignKey(
                name: "fk_quotations_location_pickup_location_id",
                table: "quotations");

            migrationBuilder.DropIndex(
                name: "ix_quotations_delivery_location_id",
                table: "quotations");

            migrationBuilder.DropIndex(
                name: "ix_quotations_pickup_location_id",
                table: "quotations");

            migrationBuilder.DropIndex(
                name: "ix_bookings_delivery_location_id",
                table: "bookings");

            migrationBuilder.DropIndex(
                name: "ix_bookings_pickup_location_id",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "delivery_location_id",
                table: "quotations");

            migrationBuilder.DropColumn(
                name: "pickup_location_id",
                table: "quotations");

            migrationBuilder.DropColumn(
                name: "service_scope",
                table: "quotations");

            migrationBuilder.DropColumn(
                name: "delivery_location_id",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "pickup_location_id",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "requested_delivery_at",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "requested_pickup_at",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "service_scope",
                table: "bookings");
        }
    }
}
