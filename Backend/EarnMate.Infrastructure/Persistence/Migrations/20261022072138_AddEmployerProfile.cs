using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace EarnMate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployerProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BusinessCategories",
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
                    table.PrimaryKey("PK_BusinessCategories", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Hubs",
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
                    table.PrimaryKey("PK_Hubs", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "EmployerProfile",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BusinessName = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    BusinessCategoryId = table.Column<int>(type: "int", nullable: false),
                    HubId = table.Column<int>(type: "int", nullable: false),
                    PanNumber = table.Column<string>(
                        type: "nvarchar(9)",
                        maxLength: 9,
                        nullable: false
                    ),
                    OwnerName = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    AcceptedTerms = table.Column<bool>(type: "bit", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployerProfile", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_EmployerProfile_BusinessCategories_BusinessCategoryId",
                        column: x => x.BusinessCategoryId,
                        principalTable: "BusinessCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_EmployerProfile_Hubs_HubId",
                        column: x => x.HubId,
                        principalTable: "Hubs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_EmployerProfile_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.InsertData(
                table: "BusinessCategories",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Cafe / Restaurant" },
                    { 2, "Retail" },
                    { 3, "Tuition / Coaching" },
                    { 4, "Hotel" },
                    { 5, "Grocery" },
                    { 6, "Delivery" },
                }
            );

            migrationBuilder.InsertData(
                table: "Hubs",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Kathmandu" },
                    { 2, "Lalitpur" },
                    { 3, "Bhaktapur" },
                    { 4, "Kirtipur" },
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BusinessCategories_Name",
                table: "BusinessCategories",
                column: "Name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmployerProfile_BusinessCategoryId",
                table: "EmployerProfile",
                column: "BusinessCategoryId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmployerProfile_HubId",
                table: "EmployerProfile",
                column: "HubId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmployerProfile_PanNumber",
                table: "EmployerProfile",
                column: "PanNumber",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Hubs_Name",
                table: "Hubs",
                column: "Name",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "EmployerProfile");

            migrationBuilder.DropTable(name: "BusinessCategories");

            migrationBuilder.DropTable(name: "Hubs");
        }
    }
}
