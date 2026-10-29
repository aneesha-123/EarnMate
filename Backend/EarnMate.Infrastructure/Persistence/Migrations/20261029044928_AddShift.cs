using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarnMate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddShift : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Shift",
                columns: table => new
                {
                    Id = table
                        .Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmployerUserId = table.Column<int>(type: "int", nullable: false),
                    ShiftRoleId = table.Column<int>(type: "int", nullable: true),
                    CustomRoleName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    StudentsNeeded = table.Column<int>(type: "int", nullable: false),
                    FloorStation = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsUrgent = table.Column<bool>(type: "bit", nullable: false),
                    HourlyRateId = table.Column<int>(type: "int", nullable: false),
                    RadiusKm = table.Column<decimal>(type: "decimal(5,1)", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Shift", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Shift_HourlyRates_HourlyRateId",
                        column: x => x.HourlyRateId,
                        principalTable: "HourlyRates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Shift_ShiftRoles_ShiftRoleId",
                        column: x => x.ShiftRoleId,
                        principalTable: "ShiftRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Shift_Users_EmployerUserId",
                        column: x => x.EmployerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ShiftSkill",
                columns: table => new
                {
                    ShiftId = table.Column<int>(type: "int", nullable: false),
                    SkillId = table.Column<int>(type: "int", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftSkill", x => new { x.ShiftId, x.SkillId });
                    table.ForeignKey(
                        name: "FK_ShiftSkill_Shift_ShiftId",
                        column: x => x.ShiftId,
                        principalTable: "Shift",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ShiftSkill_Skills_SkillId",
                        column: x => x.SkillId,
                        principalTable: "Skills",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Shift_EmployerUserId",
                table: "Shift",
                column: "EmployerUserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Shift_HourlyRateId",
                table: "Shift",
                column: "HourlyRateId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Shift_ShiftRoleId",
                table: "Shift",
                column: "ShiftRoleId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ShiftSkill_SkillId",
                table: "ShiftSkill",
                column: "SkillId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ShiftSkill");

            migrationBuilder.DropTable(name: "Shift");
        }
    }
}
