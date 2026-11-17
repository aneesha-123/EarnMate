using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using EarnMate.Infrastructure.Persistence;
using EarnMate.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// Seeds Payment + PaymentAttempt (+ optional webhook) rows for SQL concurrency tests.
/// Cleans up only IDs created by the fixture. Reuses the established SQL connection gate.
/// </summary>
public sealed class PaymentConcurrencySqlFixture : IAsyncLifetime
{
    public const string TestProviderTag = "ConcurrencyTest";

    public string? UnavailableReason { get; private set; }

    public bool IsAvailable { get; private set; }

    public string ConnectionString => SqlServerTestConnection.ConnectionString;

    public int SeedShiftId { get; private set; }

    public int SeedEmployerUserId { get; private set; }

    public async Task InitializeAsync()
    {
        IsAvailable = SqlServerTestConnection.TryConnect(out var reason);
        UnavailableReason = reason;
        if (!IsAvailable)
        {
            return;
        }

        try
        {
            await using var db = CreateDbContext();
            var seed = await ValidationDbGraphSeed.EnsureAsync(db);
            SeedShiftId = seed.ShiftId;
            SeedEmployerUserId = seed.EmployerUserId;
        }
        catch (Exception ex)
        {
            IsAvailable = false;
            UnavailableReason =
                $"NOT RUN: failed to resolve Shift seed ({ex.GetType().Name}: {ex.Message}"
                + (ex.InnerException is null ? ")" : $" | {ex.InnerException.Message})");
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void EnsureAvailable()
    {
        Assert.True(
            IsAvailable,
            UnavailableReason ?? "NOT RUN: SQL Server payment concurrency tests unavailable."
        );
    }

    public EarnMateDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<EarnMateDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;
        return new EarnMateDbContext(options);
    }

    public PaymentRepository CreatePaymentRepository(EarnMateDbContext db) =>
        new(db, NullLogger<PaymentRepository>.Instance);

    public PaymentAttemptRepository CreateAttemptRepository(EarnMateDbContext db) => new(db);

    public PaymentWebhookEventRepository CreateWebhookRepository(EarnMateDbContext db) =>
        new(db, NullLogger<PaymentWebhookEventRepository>.Instance);

    public PaymentConfirmationService CreateConfirmationService(
        EarnMateDbContext db,
        IPaymentProvider provider
    ) =>
        new(
            CreatePaymentRepository(db),
            CreateAttemptRepository(db),
            provider,
            NullLogger<PaymentConfirmationService>.Instance
        );

    public PaymentService CreatePaymentService(EarnMateDbContext db, IPaymentProvider provider)
    {
        var confirmation = CreateConfirmationService(db, provider);
        return new PaymentService(
            CreatePaymentRepository(db),
            CreateAttemptRepository(db),
            new Mock<IShiftRepository>().Object,
            provider,
            confirmation,
            NullLogger<PaymentService>.Instance
        );
    }

    public RazorpayWebhookProcessor CreateProcessor(EarnMateDbContext db, IPaymentProvider provider)
    {
        var confirmation = CreateConfirmationService(db, provider);
        var attempts = CreateAttemptRepository(db);
        var payments = CreatePaymentRepository(db);
        var parser = new RazorpayWebhookPayloadParser();
        var transferRepo = new TransferRepository(db);
        var transfers = new TransferService(
            payments,
            attempts,
            new RefundRepository(db),
            transferRepo,
            new StudentPaymentAccountRepository(db),
            new PayoutFactsReader(db),
            provider,
            new AppDbTransaction(db),
            Microsoft.Extensions.Options.Options.Create(
                new EarnMate.Application.Options.TransfersOptions { Enabled = false }
            ),
            NullLogger<TransferService>.Instance
        );
        var handler = new RazorpayWebhookEventHandler(
            parser,
            attempts,
            payments,
            confirmation,
            provider,
            transfers,
            new Mock<IStudentPaymentAccountService>().Object,
            NullLogger<RazorpayWebhookEventHandler>.Instance
        );
        var webhooks = CreateWebhookRepository(db);
        return new RazorpayWebhookProcessor(
            webhooks,
            parser,
            handler,
            NullLogger<RazorpayWebhookProcessor>.Instance
        );
    }

    public async Task<SeededPayment> InsertAwaitingPaymentAsync(
        string providerOrderId,
        decimal amount = 150m,
        string currency = "INR",
        PaymentAttemptStatus attemptStatus = PaymentAttemptStatus.Pending,
        string? providerPaymentId = null,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        var slot = await AllocateUniqueSlotAsync(db, cancellationToken);
        var now = DateTime.UtcNow;
        var payment = new Payment
        {
            ShiftId = SeedShiftId,
            EmployerUserId = SeedEmployerUserId,
            SlotNumber = slot,
            Amount = amount,
            Currency = currency,
            Provider = "Razorpay",
            Status = PaymentStatus.AwaitingProviderConfirmation,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);

        var attempt = new PaymentAttempt
        {
            PaymentId = payment.Id,
            AttemptNumber = 1,
            Provider = "Razorpay",
            ProviderOrderId = providerOrderId,
            ProviderPaymentId = providerPaymentId,
            IdempotencyKey = $"conc_{Guid.NewGuid():N}",
            Status = attemptStatus,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.PaymentAttempts.Add(attempt);
        await db.SaveChangesAsync(cancellationToken);

        return new SeededPayment(payment.Id, attempt.Id, providerOrderId, amount, currency, slot);
    }

    public async Task<int> InsertWebhookAsync(
        string eventType,
        string payloadMinimized,
        int? relatedPaymentId = null,
        PaymentWebhookProcessingStatus status = PaymentWebhookProcessingStatus.Received,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        var row = new PaymentWebhookEvent
        {
            Provider = TestProviderTag,
            ProviderEventId = $"evt_{Guid.NewGuid():N}",
            EventType = eventType,
            RelatedPaymentId = relatedPaymentId,
            ProcessingStatus = status,
            SignatureVerified = true,
            PayloadMinimized = payloadMinimized,
            ReceivedAt = DateTime.UtcNow,
            ProcessingAttempts = 0,
        };
        db.PaymentWebhookEvents.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row.Id;
    }

    public async Task ExpireWebhookLeaseAsync(
        int eventId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE dbo.PaymentWebhookEvent
            SET LockedUntil = DATEADD(SECOND, -5, SYSUTCDATETIME())
            WHERE Id = {eventId}
            """,
            cancellationToken
        );
    }

    public async Task<Payment?> LoadPaymentAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        return await db.Payments.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == paymentId, cancellationToken);
    }

    public async Task<PaymentAttempt?> LoadAttemptAsync(
        int attemptId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        return await db.PaymentAttempts.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == attemptId, cancellationToken);
    }

    public async Task<PaymentWebhookEvent?> LoadWebhookAsync(
        int eventId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        return await db.PaymentWebhookEvents.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == eventId, cancellationToken);
    }

    public async Task<int> CountAttemptsForPaymentAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        return await db.PaymentAttempts.AsNoTracking()
            .CountAsync(row => row.PaymentId == paymentId, cancellationToken);
    }

    public async Task CleanupAsync(
        int? paymentId,
        IEnumerable<int>? webhookEventIds = null,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        if (webhookEventIds is not null)
        {
            foreach (var eventId in webhookEventIds)
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM dbo.PaymentWebhookEvent WHERE Id = {eventId}",
                    cancellationToken
                );
            }
        }

        if (paymentId is not null)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM dbo.Transfer WHERE PaymentId = {paymentId.Value}",
                cancellationToken
            );
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM dbo.Refund WHERE PaymentId = {paymentId.Value}",
                cancellationToken
            );
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM dbo.PaymentAttempt WHERE PaymentId = {paymentId.Value}",
                cancellationToken
            );
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM dbo.Payment WHERE Id = {paymentId.Value}",
                cancellationToken
            );
        }
    }

    public static ProviderPaymentDetails CapturedDetails(
        string paymentId,
        string orderId,
        decimal amount,
        string currency = "INR"
    ) =>
        new()
        {
            ProviderPaymentId = paymentId,
            ProviderOrderId = orderId,
            AmountSubunits = decimal.ToInt64(
                decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero)
            ),
            Currency = currency,
            Status = "captured",
            Captured = true,
        };

    private async Task<int> AllocateUniqueSlotAsync(
        EarnMateDbContext db,
        CancellationToken cancellationToken
    )
    {
        for (var i = 0; i < 25; i++)
        {
            var slot = 800_000 + Random.Shared.Next(1, 199_000);
            var exists = await db.Payments.AsNoTracking()
                .AnyAsync(
                    row => row.ShiftId == SeedShiftId && row.SlotNumber == slot,
                    cancellationToken
                );
            if (!exists)
            {
                return slot;
            }
        }

        throw new InvalidOperationException("Could not allocate a unique Payment.SlotNumber.");
    }
}

public sealed record SeededPayment(
    int PaymentId,
    int AttemptId,
    string ProviderOrderId,
    decimal Amount,
    string Currency,
    int SlotNumber
);

[CollectionDefinition(Name)]
public sealed class PaymentConcurrencySqlCollection
    : ICollectionFixture<PaymentConcurrencySqlFixture>
{
    public const string Name = "PaymentConcurrencySql";
}
