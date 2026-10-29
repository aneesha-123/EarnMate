using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace EarnMate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddShiftLookups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HourlyRates",
                columns: table => new
                {
                    Id = table
                        .Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Amount = table.Column<int>(type: "int", nullable: false),
                    IsRecommended = table.Column<bool>(type: "bit", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HourlyRates", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "ShiftRoles",
                columns: table => new
                {
                    Id = table
                        .Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftRoles", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Skills",
                columns: table => new
                {
                    Id = table
                        .Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Skills", x => x.Id);
                }
            );

            migrationBuilder.InsertData(
                table: "HourlyRates",
                columns: new[] { "Id", "Amount", "IsRecommended" },
                values: new object[,]
                {
                    { 1, 300, false },
                    { 2, 350, true },
                    { 3, 400, false },
                    { 4, 450, false },
                }
            );

            migrationBuilder.InsertData(
                table: "ShiftRoles",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Barista & Floor Support" },
                    { 2, "Cashier & POS Billing" },
                    { 3, "Kitchen / Prep Assistant" },
                    { 4, "Weekend Rush Support" },
                    { 5, "Inventory & Stocking" },
                }
            );

            migrationBuilder.InsertData(
                table: "Skills",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Barista Experience" },
                    { 2, "eSewa / FonePay POS" },
                    { 3, "Punctual" },
                    { 4, "English Fluency" },
                    { 5, "Food Safety Certificate" },
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_HourlyRates_Amount",
                table: "HourlyRates",
                column: "Amount",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ShiftRoles_Name",
                table: "ShiftRoles",
                column: "Name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Skills_Name",
                table: "Skills",
                column: "Name",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "HourlyRates");

            migrationBuilder.DropTable(name: "ShiftRoles");

            migrationBuilder.DropTable(name: "Skills");
        }
    }
}
