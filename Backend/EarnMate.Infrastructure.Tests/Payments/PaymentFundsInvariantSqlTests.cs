using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// SQL Server invariant check against reserved refund+transfer totals on EarnMate_WebhookValidation.
/// </summary>
public sealed class PaymentFundsInvariantSqlTests : IAsyncLifetime
{
    private readonly PaymentConcurrencySqlFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task DatabaseRows_SatisfyFundsInvariants_AfterSeededConflictPrevention()
    {
        _fixture.EnsureAvailable();
        var seeded = await _fixture.InsertAwaitingPaymentAsync(
            $"order_inv_{Guid.NewGuid():N}",
            amount: 1000m,
            attemptStatus: PaymentAttemptStatus.Succeeded,
            providerPaymentId: $"pay_inv_{Guid.NewGuid():N}"
        );

        int? accountId = null;
        try
        {
            await using (var db = _fixture.CreateDbContext())
            {
                var funded = await db.Payments.SingleAsync(p => p.Id == seeded.PaymentId);
                funded.Status = PaymentStatus.Funded;
                funded.PaidAt = DateTime.UtcNow;
                await db.SaveChangesAsync();

                var studentUserId = await db
                    .Database.SqlQueryRaw<int>(
                        """
                        SELECT TOP (1) Id AS Value FROM dbo.Users ORDER BY Id
                        """
                    )
                    .FirstOrDefaultAsync();
                if (studentUserId == 0)
                {
                    return; // DEFERRED soft: no users in validation DB
                }

                var account = new StudentPaymentAccount
                {
                    StudentUserId = studentUserId,
                    Provider = "Razorpay",
                    ProviderAccountId = $"acc_inv_{Guid.NewGuid():N}",
                    AccountStatus = StudentPaymentAccountStatus.Active,
                    IsCurrent = false,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
                db.StudentPaymentAccounts.Add(account);
                await db.SaveChangesAsync();
                accountId = account.Id;

                db.Transfers.Add(
                    new Transfer
                    {
                        PaymentId = seeded.PaymentId,
                        StudentPaymentAccountId = account.Id,
                        Provider = "Razorpay",
                        IdempotencyKey = $"inv-tr-{Guid.NewGuid():N}",
                        AttemptNumber = 1,
                        Amount = 400m,
                        Currency = "INR",
                        TransferStatus = TransferStatus.Created,
                        SettlementStatus = SettlementStatus.NotStarted,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    }
                );
                db.Refunds.Add(
                    new Refund
                    {
                        PaymentId = seeded.PaymentId,
                        Provider = "Razorpay",
                        IdempotencyKey = $"inv-rf-{Guid.NewGuid():N}",
                        Amount = 300m,
                        Currency = "INR",
                        Status = RefundStatus.Pending,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    }
                );
                await db.SaveChangesAsync();
            }

            await using var verify = _fixture.CreateDbContext();
            var payment = await verify.Payments.AsNoTracking().SingleAsync(p => p.Id == seeded.PaymentId);
            var refunds = await verify
                .Refunds.AsNoTracking()
                .Where(r => r.PaymentId == seeded.PaymentId)
                .ToListAsync();
            var transfers = await verify
                .Transfers.AsNoTracking()
                .Where(t => t.PaymentId == seeded.PaymentId)
                .ToListAsync();

            var errors = PaymentFundsRules.ValidateInvariants(
                payment.Amount,
                payment.Currency,
                refunds,
                transfers
            );
            Assert.Empty(errors);
            Assert.Equal(
                300m,
                PaymentFundsRules.RemainingAvailable(payment.Amount, refunds, transfers)
            );
        }
        finally
        {
            await _fixture.CleanupAsync(seeded.PaymentId);
            if (accountId is not null)
            {
                await using var db = _fixture.CreateDbContext();
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM dbo.StudentPaymentAccount WHERE Id = {accountId.Value}"
                );
            }
        }
    }
}
