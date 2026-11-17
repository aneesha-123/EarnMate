using EarnMate.Application.Auth;
using EarnMate.Application.Candidates;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using EarnMate.Infrastructure.Persistence;
using EarnMate.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// SQL concurrency coverage for Phase 3B.7 hire + funded slot allocation.
/// </summary>
public sealed class PaymentHireAllocationSqlTests : IAsyncLifetime
{
    private string? _unavailableReason;
    private bool _available;
    private int _employerUserId;
    private int _hourlyRateId;
    private int _studentUserIdA;
    private int _studentUserIdB;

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
            _studentUserIdA = seed.StudentUserIdA;
            _studentUserIdB = seed.StudentUserIdB;
        }
        catch (Exception ex)
        {
            _available = false;
            _unavailableReason =
                $"NOT RUN: hire SQL init failed ({ex.GetType().Name}: {ex.Message}"
                + (ex.InnerException is null ? ")" : $" | {ex.InnerException.Message})");
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private void EnsureAvailable() =>
        Assert.True(_available, _unavailableReason ?? "NOT RUN: hire SQL tests unavailable.");

    private static EarnMateDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<EarnMateDbContext>()
            .UseSqlServer(SqlServerTestConnection.ConnectionString)
            .Options;
        return new EarnMateDbContext(options);
    }

    private CandidateListService CreateService(EarnMateDbContext db) =>
        new(
            new CandidateListRepository(db),
            new PaymentRepository(db, NullLogger<PaymentRepository>.Instance),
            new AppDbTransaction(db),
            new Mock<ICheckInTokenProtector>().Object,
            new Mock<INotificationDeliveryService>().Object,
            NullLogger<CandidateListService>.Instance
        );

    [Fact]
    public async Task ConcurrentHire_FinalSlot_ExactlyOneSucceeds()
    {
        EnsureAvailable();
        var shiftId = await InsertPublishedShiftAsync(studentsNeeded: 1);
        int appA = 0;
        int appB = 0;
        try
        {
            await InsertFundedPaymentAsync(shiftId, slot: 1);
            appA = await InsertAcceptedApplicationAsync(shiftId, _studentUserIdA);
            appB = await InsertAcceptedApplicationAsync(shiftId, _studentUserIdB);

            var barrier = new Barrier(2);
            var results = new CandidateHireResult[2];

            async Task Run(int index, int applicationId)
            {
                await using var db = CreateDb();
                var service = CreateService(db);
                barrier.SignalAndWait(TimeSpan.FromSeconds(20));
                results[index] = await service.HireAsync(_employerUserId, applicationId);
            }

            await Task.WhenAll(Run(0, appA), Run(1, appB));

            Assert.Equal(1, results.Count(r => r.Updated == 1));
            Assert.Equal(1, results.Count(r => r.Updated is 3 or 5 or 7 or 8));

            await using var verify = CreateDb();
            var allocated = await verify
                .Payments.AsNoTracking()
                .Where(p => p.ShiftId == shiftId && p.StudentUserId != null)
                .ToListAsync();
            Assert.Single(allocated);
            Assert.Equal(1, allocated[0].SlotNumber);
        }
        finally
        {
            await CleanupAsync(shiftId, appA, appB);
        }
    }

    [Fact]
    public async Task RepeatedHire_SameApplication_DoesNotDuplicateAllocation()
    {
        EnsureAvailable();
        var shiftId = await InsertPublishedShiftAsync(studentsNeeded: 1);
        var appId = 0;
        try
        {
            await InsertFundedPaymentAsync(shiftId, slot: 1);
            appId = await InsertAcceptedApplicationAsync(shiftId, _studentUserIdA);

            await using var db1 = CreateDb();
            var first = await CreateService(db1).HireAsync(_employerUserId, appId);
            Assert.Equal(1, first.Updated);
            Assert.Equal(1, first.SlotNumber);

            await using var db2 = CreateDb();
            var second = await CreateService(db2).HireAsync(_employerUserId, appId);
            Assert.Equal(6, second.Updated);

            await using var verify = CreateDb();
            var count = await verify.Payments.CountAsync(p =>
                p.ShiftId == shiftId && p.ApplicationId == appId
            );
            Assert.Equal(1, count);
        }
        finally
        {
            await CleanupAsync(shiftId, appId);
        }
    }

    [Fact]
    public async Task TwoStudents_CannotShareSameSlot()
    {
        EnsureAvailable();
        var shiftId = await InsertPublishedShiftAsync(studentsNeeded: 2);
        int appA = 0;
        int appB = 0;
        try
        {
            await InsertFundedPaymentAsync(shiftId, slot: 1);
            await InsertFundedPaymentAsync(shiftId, slot: 2);
            appA = await InsertAcceptedApplicationAsync(shiftId, _studentUserIdA);
            appB = await InsertAcceptedApplicationAsync(shiftId, _studentUserIdB);

            await using var db1 = CreateDb();
            var first = await CreateService(db1).HireAsync(_employerUserId, appA);
            Assert.Equal(1, first.Updated);

            await using var db2 = CreateDb();
            var second = await CreateService(db2).HireAsync(_employerUserId, appB);
            Assert.Equal(1, second.Updated);

            Assert.NotEqual(first.PaymentId, second.PaymentId);
            Assert.NotEqual(first.SlotNumber, second.SlotNumber);
        }
        finally
        {
            await CleanupAsync(shiftId, appA, appB);
        }
    }

    private async Task<int> InsertPublishedShiftAsync(int studentsNeeded)
    {
        await using var db = CreateDb();
        var start = DateTime.UtcNow.AddDays(3);
        var shift = new Shift
        {
            EmployerUserId = _employerUserId,
            CustomRoleName = "HireAllocTest",
            StudentsNeeded = studentsNeeded,
            FloorStation = "Hire-Test",
            StartsAt = start,
            EndsAt = start.AddHours(2),
            IsUrgent = false,
            HourlyRateId = _hourlyRateId,
            RadiusKm = 2,
            Status = ShiftStatus.Published,
            PublishedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            EscrowAmount = 200m,
        };
        db.Shifts.Add(shift);
        await db.SaveChangesAsync();
        return shift.Id;
    }

    private async Task InsertFundedPaymentAsync(int shiftId, int slot)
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
                Status = PaymentStatus.Funded,
                CreatedAt = now,
                UpdatedAt = now,
                PaidAt = now,
            }
        );
        await db.SaveChangesAsync();
    }

    private async Task<int> InsertAcceptedApplicationAsync(int shiftId, int studentUserId)
    {
        await using var db = CreateDb();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO dbo.ShiftApplication
                (ShiftId, StudentUserId, Status, CreatedAt, OfferedAt, AcceptedAt, Note)
            VALUES
                ({shiftId}, {studentUserId}, CAST(6 AS tinyint), SYSUTCDATETIME(), SYSUTCDATETIME(), SYSUTCDATETIME(), N'hire-alloc-test');
            """
        );
        return await db
            .Database.SqlQueryRaw<int>(
                """
                SELECT TOP (1) Id AS Value
                FROM dbo.ShiftApplication
                WHERE ShiftId = {0} AND StudentUserId = {1}
                ORDER BY Id DESC
                """,
                shiftId,
                studentUserId
            )
            .FirstAsync();
    }

    private static async Task CleanupAsync(int shiftId, params int[] applicationIds)
    {
        await using var db = CreateDb();
        _ = applicationIds;
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM dbo.ShiftCheckInCode WHERE ShiftId = {shiftId}"
        );
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM dbo.ShiftAttendance WHERE ShiftId = {shiftId}"
        );
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM dbo.ShiftApplication WHERE ShiftId = {shiftId}"
        );
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM dbo.PaymentAttempt WHERE PaymentId IN (SELECT Id FROM dbo.Payment WHERE ShiftId = {shiftId})"
        );
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM dbo.Payment WHERE ShiftId = {shiftId}"
        );
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM dbo.ShiftSkill WHERE ShiftId = {shiftId}"
        );
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Shift WHERE Id = {shiftId}");
    }
}
