using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace EarnMate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Colleges",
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
                    table.PrimaryKey("PK_Colleges", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Courses",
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
                    table.PrimaryKey("PK_Courses", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Semesters",
                columns: table => new
                {
                    Id = table
                        .Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Number = table.Column<int>(type: "int", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Semesters", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "StudentProfile",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    FullName = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    CollegeId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    SemesterId = table.Column<int>(type: "int", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentProfile", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_StudentProfile_Colleges_CollegeId",
                        column: x => x.CollegeId,
                        principalTable: "Colleges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_StudentProfile_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_StudentProfile_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_StudentProfile_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.InsertData(
                table: "Colleges",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Tribhuvan University" },
                    { 2, "Kathmandu University" },
                    { 3, "Pulchowk Campus" },
                    { 4, "Kathmandu Engineering College" },
                    { 5, "St. Xavier's College" },
                }
            );

            migrationBuilder.InsertData(
                table: "Courses",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "B.E. Computer Engineering" },
                    { 2, "B.E. Civil Engineering" },
                    { 3, "BCA" },
                    { 4, "BBA" },
                    { 5, "BSc CSIT" },
                }
            );

            migrationBuilder.InsertData(
                table: "Semesters",
                columns: new[] { "Id", "Name", "Number" },
                values: new object[,]
                {
                    { 1, "1st Semester", 1 },
                    { 2, "2nd Semester", 2 },
                    { 3, "3rd Semester", 3 },
                    { 4, "4th Semester", 4 },
                    { 5, "5th Semester", 5 },
                    { 6, "6th Semester", 6 },
                    { 7, "7th Semester", 7 },
                    { 8, "8th Semester", 8 },
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Colleges_Name",
                table: "Colleges",
                column: "Name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Courses_Name",
                table: "Courses",
                column: "Name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Semesters_Number",
                table: "Semesters",
                column: "Number",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_StudentProfile_CollegeId",
                table: "StudentProfile",
                column: "CollegeId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StudentProfile_CourseId",
                table: "StudentProfile",
                column: "CourseId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StudentProfile_SemesterId",
                table: "StudentProfile",
                column: "SemesterId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "StudentProfile");

            migrationBuilder.DropTable(name: "Colleges");

            migrationBuilder.DropTable(name: "Courses");

            migrationBuilder.DropTable(name: "Semesters");
        }
    }
}
