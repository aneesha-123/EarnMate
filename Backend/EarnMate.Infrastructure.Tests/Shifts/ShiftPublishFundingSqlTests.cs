using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using EarnMate.Application.Shifts;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using EarnMate.Infrastructure.Persistence;
using EarnMate.Infrastructure.Repositories;
using EarnMate.Infrastructure.Tests.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Infrastructure.Tests.Shifts;

/// <summary>
/// SQL integration coverage for Phase 3B.6 publish funding gate + serializable transaction.
/// Skips when local SQL Server / schema is unavailable.
/// </summary>
public sealed class ShiftPublishFundingSqlTests : IAsyncLifetime
{
    private string? _unavailableReason;
    private bool _available;
    private int _employerUserId;
    private int _hourlyRateId;

    public async Task InitializeAsync()
    {
        _available = SqlServerTestConnection.TryConnect(out _unavailableReason);
        if (!_available)
        {
            return;
        }

        try
        {
            await using var db = CreateDb();
            var seed = await ValidationDbGraphSeed.EnsureAsync(db);
            _employerUserId = seed.EmployerUserId;
            _hourlyRateId = seed.HourlyRateId;
        }
        catch (Exception ex)
        {
            _available = false;
            _unavailableReason =
                $"NOT RUN: failed to seed publish SQL context ({ex.GetType().Name}: {ex.Message}"
                + (ex.InnerException is null ? ")" : $" | {ex.InnerException.Message})");
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private void EnsureAvailable() =>
        Assert.True(_available, _unavailableReason ?? "NOT RUN: SQL publish tests unavailable.");

    private static EarnMateDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<EarnMateDbContext>()
            .UseSqlServer(SqlServerTestConnection.ConnectionString)
            .Options;
        return new EarnMateDbContext(options);
    }

    private ShiftService CreateService(EarnMateDbContext db) =>
        new(
            new ShiftRepository(db),
            new PaymentRepository(db, NullLogger<PaymentRepository>.Instance),
            new PaymentAttemptRepository(db),
            new AppDbTransaction(db),
            new Mock<INotificationDeliveryService>().Object,
            NullLogger<ShiftService>.Instance
        );

    [Fact]
    public async Task Publish_Unfunded_LeavesDraft_AndReportsSlots()
    {
        EnsureAvailable();
        var shiftId = await InsertDraftShiftAsync(studentsNeeded: 2);
        try
        {
            await InsertPaymentAsync(shiftId, slot: 1, PaymentStatus.Funded, paidAt: DateTime.UtcNow);
            await InsertPaymentAsync(shiftId, slot: 2, PaymentStatus.Pending, paidAt: null);

            await using var db = CreateDb();
            var result = await CreateService(db).PublishAsync(_employerUserId, shiftId);

            Assert.True(result.Conflict);
            Assert.Equal(new[] { 2 }, result.UnfundedSlots);
            Assert.Equal(ShiftStatus.Draft, await LoadStatusAsync(shiftId));
        }
        finally
        {
            await CleanupAsync(shiftId);
        }
    }

    [Fact]
    public async Task Publish_AllFunded_PublishesOnce()
    {
        EnsureAvailable();
        var shiftId = await InsertDraftShiftAsync(studentsNeeded: 2);
        try
        {
            await InsertPaymentAsync(shiftId, slot: 1, PaymentStatus.Funded, paidAt: DateTime.UtcNow);
            await InsertPaymentAsync(shiftId, slot: 2, PaymentStatus.Funded, paidAt: DateTime.UtcNow);

            await using var db = CreateDb();
            var result = await CreateService(db).PublishAsync(_employerUserId, shiftId);

            Assert.True(result.Succeeded);
            Assert.Equal(ShiftStatus.Published, await LoadStatusAsync(shiftId));
        }
        finally
        {
            await CleanupAsync(shiftId);
        }
    }

    [Fact]
    public async Task Publish_ConcurrentAttempts_SinglePublishedOutcome()
    {
        EnsureAvailable();
        var shiftId = await InsertDraftShiftAsync(studentsNeeded: 1);
        try
        {
            await InsertPaymentAsync(shiftId, slot: 1, PaymentStatus.Funded, paidAt: DateTime.UtcNow);

            var barrier = new Barrier(2);
            var results = new SaveShiftResult[2];

            async Task Run(int index)
            {
                await using var db = CreateDb();
                var service = CreateService(db);
                barrier.SignalAndWait(TimeSpan.FromSeconds(15));
                results[index] = await service.PublishAsync(_employerUserId, shiftId);
            }

            await Task.WhenAll(Run(0), Run(1));

            var succeeded = results.Count(r => r.Succeeded);
            var failedAsNonDraft = results.Count(r =>
                !r.Succeeded && r.Error is not null && r.Error.Contains("draft", StringComparison.OrdinalIgnoreCase)
            );
            var conflicted = results.Count(r => r.Conflict);

            Assert.Equal(1, succeeded);
            Assert.Equal(1, failedAsNonDraft + conflicted);
            Assert.Equal(ShiftStatus.Published, await LoadStatusAsync(shiftId));
        }
        finally
        {
            await CleanupAsync(shiftId);
        }
    }

    private async Task<int> InsertDraftShiftAsync(int studentsNeeded)
    {
        await using var db = CreateDb();
        var start = DateTime.UtcNow.AddDays(2);
        var shift = new Shift
        {
            EmployerUserId = _employerUserId,
            CustomRoleName = "PublishGateTest",
            StudentsNeeded = studentsNeeded,
            FloorStation = "Gate-Test",
            StartsAt = start,
            EndsAt = start.AddHours(2),
            IsUrgent = false,
            HourlyRateId = _hourlyRateId,
            RadiusKm = 2,
            Status = ShiftStatus.Draft,
            CreatedAt = DateTime.UtcNow,
        };
        db.Shifts.Add(shift);
        await db.SaveChangesAsync();
        return shift.Id;
    }

    private async Task InsertPaymentAsync(
        int shiftId,
        int slot,
        PaymentStatus status,
        DateTime? paidAt
    )
    {
        await using var db = CreateDb();
        var now = DateTime.UtcNow;
        db.Payments.Add(
            new Payment
            {
                ShiftId = shiftId,
                EmployerUserId = _employerUserId,
                SlotNumber = slot,
                Amount = 150m,
                Currency = "INR",
                Provider = "Razorpay",
                Status = status,
                CreatedAt = now,
                UpdatedAt = now,
                PaidAt = paidAt,
            }
        );
        await db.SaveChangesAsync();
    }

    private static async Task<ShiftStatus> LoadStatusAsync(int shiftId)
    {
        await using var db = CreateDb();
        return await db.Shifts.AsNoTracking().Where(s => s.Id == shiftId).Select(s => s.Status).SingleAsync();
    }

    private static async Task CleanupAsync(int shiftId)
    {
        await using var db = CreateDb();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM dbo.Payment WHERE ShiftId = {shiftId}"
        );
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Shift WHERE Id = {shiftId}");
    }
}
