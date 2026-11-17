namespace EarnMate.Application.Tests.Payments;

/// <summary>
/// Integration test plan for concurrent CreateForSlotAsync against SQL Server.
/// Mocked unit tests do NOT prove unique-index race behavior.
/// </summary>
/// <remarks>
/// Setup:
/// 1. Use a disposable SQL Server database (LocalDB / Testcontainers).
/// 2. Apply existing migrations once (do not create new migrations in the payment phase).
/// 3. Seed one Draft shift owned by an employer with StudentsNeeded &gt;= 1 and a valid HourlyRate.
///
/// Test procedure (two separate DbContext / DI scopes):
/// 1. Build two independent service scopes, each with its own EarnMateDbContext.
/// 2. Call CreateForSlotAsync concurrently for the same ShiftId + SlotNumber.
/// 3. Await Task.WhenAll.
///
/// Assertions:
/// - Exactly one call Succeeded with a new Pending payment Id.
/// - The other call returns Conflict (unique 2601/2627 path) with the winner's payment Data,
///   OR ConcurrencyConflict mapped to Fail if applicable.
/// - dbo.Payment contains exactly one row for that (ShiftId, SlotNumber).
/// - Failed DbContexts detach the losing Added entry (no accidental second insert on later SaveChanges).
///
/// Do not enable this as a CI unit test until SQL Server fixtures exist.
/// </remarks>
public class ConcurrentPaymentCreationIntegrationPlan
{
    [Fact(
        Skip = "Requires two separate DbContext instances against SQL Server; mocked tests are not proof of concurrency."
    )]
    public void Concurrent_CreateForSlot_SameSlot_OnlyOneRowPersists()
    {
        // Intentionally empty — see class remarks for the SQL Server integration plan.
    }
}
