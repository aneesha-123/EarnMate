using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarnMate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentWebhookEventLeaseColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClaimToken",
                table: "PaymentWebhookEvent",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LockedUntil",
                table: "PaymentWebhookEvent",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ProcessingStartedAt",
                table: "PaymentWebhookEvent",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWebhookEvent_Status_LockedUntil",
                table: "PaymentWebhookEvent",
                columns: new[] { "ProcessingStatus", "LockedUntil" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentWebhookEvent_Status_LockedUntil",
                table: "PaymentWebhookEvent");

            migrationBuilder.DropColumn(
                name: "ClaimToken",
                table: "PaymentWebhookEvent");

            migrationBuilder.DropColumn(
                name: "LockedUntil",
                table: "PaymentWebhookEvent");

            migrationBuilder.DropColumn(
                name: "ProcessingStartedAt",
                table: "PaymentWebhookEvent");
        }
    }
}
