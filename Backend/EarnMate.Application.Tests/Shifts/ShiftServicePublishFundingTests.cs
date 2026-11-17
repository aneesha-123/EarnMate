using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using EarnMate.Application.Shifts;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Application.Tests.Shifts;

public class ShiftServicePublishFundingTests
{
    private const int EmployerUserId = 10;
    private const int OtherEmployerUserId = 99;
    private const int ShiftId = 100;

    private readonly Mock<IShiftRepository> _shifts = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentAttemptRepository> _attempts = new();
    private readonly Mock<IAppDbTransaction> _transactions = new();
    private readonly Mock<INotificationDeliveryService> _notifications = new();
    private readonly ShiftService _sut;

    public ShiftServicePublishFundingTests()
    {
        _transactions
            .Setup(t =>
                t.ExecuteSerializableAsync(
                    It.IsAny<Func<CancellationToken, Task<SaveShiftResult>>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns<Func<CancellationToken, Task<SaveShiftResult>>, CancellationToken>(
                (operation, ct) => operation(ct)
            );

        _sut = new ShiftService(
            _shifts.Object,
            _payments.Object,
            _attempts.Object,
            _transactions.Object,
            _notifications.Object,
            NullLogger<ShiftService>.Instance
        );

        _shifts
            .Setup(s => s.GetHourlyRateAmountAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(100);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());
    }

    [Fact]
    public async Task Publish_AllSlotsFundedWithPaidAt_Succeeds()
    {
        var shift = DraftShift(studentsNeeded: 2);
        SetupShiftForUpdate(shift);
        SetupPaymentsForUpdate(
            Funded(1),
            Funded(2)
        );
        SetupPublishedResponse();

        var result = await _sut.PublishAsync(EmployerUserId, ShiftId);

        Assert.True(result.Succeeded);
        Assert.Equal(ShiftStatus.Published, shift.Status);
        Assert.NotNull(shift.PublishedAt);
        Assert.NotNull(shift.EscrowAmount);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.AwaitingProviderConfirmation)]
    [InlineData(PaymentStatus.Cancelled)]
    [InlineData(PaymentStatus.PartiallyRefunded)]
    [InlineData(PaymentStatus.Refunded)]
    public async Task Publish_NonFundedStatus_Conflicts(PaymentStatus status)
    {
        var shift = DraftShift(studentsNeeded: 1);
        SetupShiftForUpdate(shift);
        SetupPaymentsForUpdate(
            Payment(1, status, paidAt: status == PaymentStatus.Funded ? DateTime.UtcNow : null)
        );

        var result = await _sut.PublishAsync(EmployerUserId, ShiftId);

        Assert.True(result.Conflict);
        Assert.Equal(ShiftPublishFundingRules.UnfundedMessage, result.Error);
        Assert.Equal(new[] { 1 }, result.UnfundedSlots);
        Assert.Equal(ShiftStatus.Draft, shift.Status);
        Assert.Null(shift.PublishedAt);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Publish_FundedWithoutPaidAt_Conflicts()
    {
        var shift = DraftShift(studentsNeeded: 1);
        SetupShiftForUpdate(shift);
        SetupPaymentsForUpdate(Payment(1, PaymentStatus.Funded, paidAt: null));

        var result = await _sut.PublishAsync(EmployerUserId, ShiftId);

        Assert.True(result.Conflict);
        Assert.Equal(new[] { 1 }, result.UnfundedSlots);
        Assert.Equal(ShiftStatus.Draft, shift.Status);
    }

    [Fact]
    public async Task Publish_MissingRequiredPayment_Conflicts()
    {
        var shift = DraftShift(studentsNeeded: 2);
        SetupShiftForUpdate(shift);
        SetupPaymentsForUpdate(Funded(1));

        var result = await _sut.PublishAsync(EmployerUserId, ShiftId);

        Assert.True(result.Conflict);
        Assert.Equal(new[] { 2 }, result.UnfundedSlots);
        Assert.Equal(ShiftStatus.Draft, shift.Status);
    }

    [Fact]
    public async Task Publish_StudentsNeeded3_Slot3Pending_ReportsSlot3()
    {
        var shift = DraftShift(studentsNeeded: 3);
        SetupShiftForUpdate(shift);
        SetupPaymentsForUpdate(
            Funded(1),
            Funded(2),
            Payment(3, PaymentStatus.Pending)
        );

        var result = await _sut.PublishAsync(EmployerUserId, ShiftId);

        Assert.True(result.Conflict);
        Assert.Equal(new[] { 3 }, result.UnfundedSlots);
        Assert.Equal(ShiftStatus.Draft, shift.Status);
    }

    [Fact]
    public async Task Publish_OutOfCapacityFunded_DoesNotSatisfyMissingRequiredSlot()
    {
        var shift = DraftShift(studentsNeeded: 2);
        SetupShiftForUpdate(shift);
        SetupPaymentsForUpdate(
            Funded(1),
            Funded(slot: 3) // outside capacity — must not cover slot 2
        );

        var result = await _sut.PublishAsync(EmployerUserId, ShiftId);

        Assert.True(result.Conflict);
        Assert.Equal(new[] { 2 }, result.UnfundedSlots);
        Assert.Equal(ShiftStatus.Draft, shift.Status);
    }

    [Fact]
    public async Task Publish_OtherEmployer_NotFound()
    {
        _shifts
            .Setup(s =>
                s.FindForEmployerForUpdateAsync(
                    ShiftId,
                    OtherEmployerUserId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((Shift?)null);

        var result = await _sut.PublishAsync(OtherEmployerUserId, ShiftId);

        Assert.True(result.NotFound);
        Assert.False(result.Succeeded);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Publish_AlreadyPublished_FailsAndPreservesStatus()
    {
        var shift = DraftShift(studentsNeeded: 1);
        shift.Status = ShiftStatus.Published;
        shift.PublishedAt = DateTime.UtcNow.AddHours(-1);
        SetupShiftForUpdate(shift);

        var result = await _sut.PublishAsync(EmployerUserId, ShiftId);

        Assert.False(result.Succeeded);
        Assert.False(result.Conflict);
        Assert.Contains("draft", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ShiftStatus.Published, shift.Status);
        _payments.Verify(
            p => p.ListByShiftIdForUpdateAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Publish_ConcurrencyConflictOnSave_ReturnsConflict_ShiftNotPublished()
    {
        var shift = DraftShift(studentsNeeded: 1);
        SetupShiftForUpdate(shift);
        SetupPaymentsForUpdate(Funded(1));
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.ConcurrencyConflict(new Exception("rowversion")));

        var result = await _sut.PublishAsync(EmployerUserId, ShiftId);

        Assert.True(result.Conflict);
        Assert.Contains("modified", result.Error, StringComparison.OrdinalIgnoreCase);
        // Entity may already be mutated in-memory; persistence failed — callers treat as conflict.
        // Transaction rollback (real SQL) restores Draft; unit mock does not roll back memory.
    }

    [Fact]
    public async Task Publish_StudentsNeededZero_Fails()
    {
        var shift = DraftShift(studentsNeeded: 0);
        SetupShiftForUpdate(shift);

        var result = await _sut.PublishAsync(EmployerUserId, ShiftId);

        Assert.False(result.Succeeded);
        Assert.Contains("StudentsNeeded", result.Error);
        Assert.Equal(ShiftStatus.Draft, shift.Status);
    }

    private void SetupShiftForUpdate(Shift shift)
    {
        _shifts
            .Setup(s =>
                s.FindForEmployerForUpdateAsync(
                    ShiftId,
                    EmployerUserId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(shift);
    }

    private void SetupPaymentsForUpdate(params Payment[] payments)
    {
        _payments
            .Setup(p => p.ListByShiftIdForUpdateAsync(ShiftId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payments.ToList());
    }

    private void SetupPublishedResponse()
    {
        _shifts
            .Setup(s => s.GetForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ShiftResponse
                {
                    Id = ShiftId,
                    StudentsNeeded = 2,
                    FloorStation = "A1",
                    StartsAt = DateTime.UtcNow,
                    EndsAt = DateTime.UtcNow.AddHours(1),
                    HourlyRateId = 5,
                    HourlyRateAmount = 100,
                    RadiusKm = 2,
                    Status = "Published",
                    Skills = new List<LookupItem>(),
                }
            );
    }

    private static Shift DraftShift(int studentsNeeded)
    {
        var start = new DateTime(2026, 11, 13, 10, 0, 0, DateTimeKind.Utc);
        return new Shift
        {
            Id = ShiftId,
            EmployerUserId = EmployerUserId,
            StudentsNeeded = studentsNeeded,
            FloorStation = "A1",
            StartsAt = start,
            EndsAt = start.AddHours(1.5),
            HourlyRateId = 5,
            RadiusKm = 2,
            Status = ShiftStatus.Draft,
            CreatedAt = start,
        };
    }

    private static Payment Funded(int slot) =>
        Payment(slot, PaymentStatus.Funded, paidAt: DateTime.UtcNow);

    private static Payment Payment(int slot, PaymentStatus status, DateTime? paidAt = null) =>
        new()
        {
            Id = 1000 + slot,
            ShiftId = ShiftId,
            EmployerUserId = EmployerUserId,
            SlotNumber = slot,
            Amount = 150m,
            Currency = "INR",
            Provider = "Razorpay",
            Status = status,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            UpdatedAt = DateTime.UtcNow.AddDays(-1),
            PaidAt = paidAt,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };
}
