using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EarnMate.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPasswordReset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF OBJECT_ID(N'dbo.PasswordReset', N'U') IS NULL
                BEGIN
                    CREATE TABLE [PasswordReset] (
                        [Id] int NOT NULL IDENTITY,
                        [UserId] int NOT NULL,
                        [CodeHash] nvarchar(64) NOT NULL,
                        [ResetTokenHash] nvarchar(64) NULL,
                        [CodeVerified] bit NOT NULL,
                        [AttemptCount] int NOT NULL,
                        [ExpiresAt] datetime2 NOT NULL,
                        [CreateAt] datetime2 NOT NULL,
                        [UsedAt] datetime2 NULL,
                        CONSTRAINT [PK_PasswordReset] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_PasswordReset_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
                    );
                    CREATE INDEX [IX_PasswordReset_ResetTokenHash] ON [PasswordReset] ([ResetTokenHash]);
                    CREATE INDEX [IX_PasswordReset_UserId] ON [PasswordReset] ([UserId]);
                END
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF OBJECT_ID(N'dbo.PasswordReset', N'U') IS NOT NULL
                    DROP TABLE [PasswordReset];
                """
            );
        }
    }
}
