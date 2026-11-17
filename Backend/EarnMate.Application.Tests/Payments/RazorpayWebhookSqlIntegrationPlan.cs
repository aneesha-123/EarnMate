namespace EarnMate.Application.Tests.Payments;

/// <summary>
/// SQL Server integration tests required for Phase 3B.1 durable receipt — not covered by mocks.
/// Do not mark these as passed until executed against a real database.
/// </summary>
public class RazorpayWebhookSqlIntegrationPlan
{
    [Fact(Skip = "Requires SQL Server + PaymentWebhookEvent table; run manually in Phase 3B integration suite.")]
    public void DuplicateProviderEventId_Insert_IsRejectedByUniqueIndex()
    {
        // Arrange: insert Received row for (Razorpay, evt_x).
        // Act: second insert same Provider + ProviderEventId.
        // Assert: SQL 2601/2627; application maps to Duplicate / HTTP 200.
    }

    [Fact(Skip = "Requires SQL Server; run manually in Phase 3B integration suite.")]
    public void ConcurrentDuplicateDeliveries_OnlyOneRowPersists()
    {
        // Two parallel ReceiveAsync with same event id and valid signature.
        // Assert: exactly one PaymentWebhookEvent row; both callers get Accepted or Duplicate.
    }
}
