using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarnMate.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddStudentPaymentAccountOnboardingColumns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "OnboardingReferenceId",
            table: "StudentPaymentAccount",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "ProviderProductId",
            table: "StudentPaymentAccount",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "ProviderActivationStatus",
            table: "StudentPaymentAccount",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "FailureReason",
            table: "StudentPaymentAccount",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true
        );

        migrationBuilder.AddColumn<DateTime>(
            name: "LastSyncedAt",
            table: "StudentPaymentAccount",
            type: "datetime2",
            nullable: true
        );

        migrationBuilder.CreateIndex(
            name: "IX_StudentPaymentAccount_Provider_OnboardingReferenceId",
            table: "StudentPaymentAccount",
            columns: new[] { "Provider", "OnboardingReferenceId" },
            unique: true,
            filter: "[OnboardingReferenceId] IS NOT NULL"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_StudentPaymentAccount_Provider_OnboardingReferenceId",
            table: "StudentPaymentAccount"
        );

        migrationBuilder.DropColumn(name: "OnboardingReferenceId", table: "StudentPaymentAccount");
        migrationBuilder.DropColumn(name: "ProviderProductId", table: "StudentPaymentAccount");
        migrationBuilder.DropColumn(
            name: "ProviderActivationStatus",
            table: "StudentPaymentAccount"
        );
        migrationBuilder.DropColumn(name: "FailureReason", table: "StudentPaymentAccount");
        migrationBuilder.DropColumn(name: "LastSyncedAt", table: "StudentPaymentAccount");
    }
}
