using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarnMate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublishShift : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "EscrowAmount",
                table: "Shift",
                type: "decimal(18,2)",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "PublishedAt",
                table: "Shift",
                type: "datetime2",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "EscrowAmount", table: "Shift");

            migrationBuilder.DropColumn(name: "PublishedAt", table: "Shift");
        }
    }
}
