using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using EarnMate.Infrastructure.Persistence;

#nullable disable

namespace EarnMate.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(EarnMateDbContext))]
    [Migration("20261106133000_AddShiftCheckInCode")]
    public partial class AddShiftCheckInCode : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF OBJECT_ID(N'dbo.ShiftCheckInCode', N'U') IS NULL
                BEGIN
                    CREATE TABLE [ShiftCheckInCode] (
                        [Id] int NOT NULL IDENTITY,
                        [EmployerUserId] int NOT NULL,
                        [StudentUserId] int NOT NULL,
                        [ShiftId] int NOT NULL,
                        [ApplicationId] int NOT NULL,
                        [TokenHash] nvarchar(64) NOT NULL,
                        [ProtectedToken] nvarchar(max) NOT NULL,
                        [CreatedAt] datetime2 NOT NULL,
                        CONSTRAINT [PK_ShiftCheckInCode] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_ShiftCheckInCode_Users_EmployerUserId] FOREIGN KEY ([EmployerUserId]) REFERENCES [Users] ([Id]),
                        CONSTRAINT [FK_ShiftCheckInCode_Users_StudentUserId] FOREIGN KEY ([StudentUserId]) REFERENCES [Users] ([Id]),
                        CONSTRAINT [FK_ShiftCheckInCode_Shift_ShiftId] FOREIGN KEY ([ShiftId]) REFERENCES [Shift] ([Id])
                    );
                    CREATE UNIQUE INDEX [IX_ShiftCheckInCode_TokenHash] ON [ShiftCheckInCode] ([TokenHash]);
                    CREATE UNIQUE INDEX [IX_ShiftCheckInCode_ApplicationId] ON [ShiftCheckInCode] ([ApplicationId]);
                    CREATE UNIQUE INDEX [IX_ShiftCheckInCode_EmployerUserId_ShiftId_StudentUserId] ON [ShiftCheckInCode] ([EmployerUserId], [ShiftId], [StudentUserId]);
                END
                """
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF OBJECT_ID(N'dbo.ShiftCheckInCode', N'U') IS NOT NULL
                    DROP TABLE [ShiftCheckInCode];
                """
            );
        }
    }
}
