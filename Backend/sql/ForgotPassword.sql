/*
  Forgot-password only (PasswordReset table).
  For the full combined Module-1 scripts (PasswordReset + AcceptedAt + OfferAccept + StudentApplicationList),
  run: Backend/sql/EarnMate-All-Scripts.sql
*/

USE EarnMate;
GO

IF OBJECT_ID(N'dbo.PasswordReset', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PasswordReset
    (
        Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_PasswordReset PRIMARY KEY,
        UserId int NOT NULL,
        CodeHash nvarchar(64) NOT NULL,
        ResetTokenHash nvarchar(64) NULL,
        CodeVerified bit NOT NULL CONSTRAINT DF_PasswordReset_CodeVerified DEFAULT (0),
        AttemptCount int NOT NULL CONSTRAINT DF_PasswordReset_AttemptCount DEFAULT (0),
        ExpiresAt datetime2 NOT NULL,
        CreateAt datetime2 NOT NULL CONSTRAINT DF_PasswordReset_CreateAt DEFAULT (SYSUTCDATETIME()),
        UsedAt datetime2 NULL,
        CONSTRAINT FK_PasswordReset_Users_UserId
            FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_PasswordReset_UserId ON dbo.PasswordReset (UserId);
    CREATE INDEX IX_PasswordReset_ResetTokenHash ON dbo.PasswordReset (ResetTokenHash);
END
GO

SELECT OBJECT_ID(N'dbo.PasswordReset', N'U') AS PasswordResetObjectId;
GO
