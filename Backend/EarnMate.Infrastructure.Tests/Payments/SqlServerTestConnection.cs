using Microsoft.Data.SqlClient;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// Local SQL Server gate for webhook claim integration tests.
/// Override with env EarnMate__WebhookClaimTestConnection if needed.
/// Never points at production by default.
/// </summary>
public static class SqlServerTestConnection
{
    /// <summary>
    /// Defaults to the dedicated validation database. Never use the shared EarnMate DB
    /// for payment concurrency tests unless explicitly overridden via env.
    /// </summary>
    public const string DefaultLocal =
        "Server=localhost;Database=EarnMate_WebhookValidation;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=3";

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("EarnMate__WebhookClaimTestConnection")
        ?? DefaultLocal;

    public static bool TryConnect(out string? unavailableReason)
    {
        unavailableReason = null;
        try
        {
            using var connection = new SqlConnection(ConnectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                """
                SELECT 1
                FROM sys.columns
                WHERE object_id = OBJECT_ID('dbo.PaymentWebhookEvent')
                  AND name = 'ClaimToken';
                """;
            var scalar = command.ExecuteScalar();
            if (scalar is null || scalar is DBNull)
            {
                unavailableReason =
                    "NOT RUN: dbo.PaymentWebhookEvent.ClaimToken missing — apply lease migration first.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            unavailableReason = $"NOT RUN: SQL Server unavailable ({ex.GetType().Name}: {ex.Message})";
            return false;
        }
    }
}
