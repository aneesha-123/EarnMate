using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using EarnMate.Infrastructure.Persistence;

#nullable disable

namespace EarnMate.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(EarnMateDbContext))]
    [Migration("20261107150000_AddShiftAttendance")]
    public partial class AddShiftAttendance : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF OBJECT_ID(N'dbo.ShiftAttendance', N'U') IS NULL
                BEGIN
                    CREATE TABLE [ShiftAttendance] (
                        [Id] int NOT NULL IDENTITY,
                        [EmployerUserId] int NOT NULL,
                        [StudentUserId] int NOT NULL,
                        [ShiftId] int NOT NULL,
                        [ApplicationId] int NOT NULL,
                        [CheckedInAt] datetime2 NULL,
                        [CheckedOutAt] datetime2 NULL,
                        [CheckedInByUserId] int NULL,
                        [CheckedOutByUserId] int NULL,
                        [CreatedAt] datetime2 NOT NULL,
                        CONSTRAINT [PK_ShiftAttendance] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_ShiftAttendance_Users_EmployerUserId] FOREIGN KEY ([EmployerUserId]) REFERENCES [Users] ([Id]),
                        CONSTRAINT [FK_ShiftAttendance_Users_StudentUserId] FOREIGN KEY ([StudentUserId]) REFERENCES [Users] ([Id]),
                        CONSTRAINT [FK_ShiftAttendance_Shift_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [Shift] ([Id])
                    );
                    CREATE UNIQUE INDEX [IX_ShiftAttendance_ApplicationId] ON [ShiftAttendance] ([ApplicationId]);
                    CREATE UNIQUE INDEX [IX_ShiftAttendance_EmployerUserId_ShiftId_StudentUserId]
                        ON [ShiftAttendance] ([EmployerUserId], [ShiftId], [StudentUserId]);
                END
                """
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF OBJECT_ID(N'dbo.ShiftAttendance', N'U') IS NOT NULL
                    DROP TABLE [ShiftAttendance];
                """
            );
        }
    }
}
