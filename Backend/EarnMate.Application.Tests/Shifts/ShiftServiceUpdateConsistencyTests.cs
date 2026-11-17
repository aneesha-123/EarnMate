using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using EarnMate.Application.Shifts;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Application.Tests.Shifts;

public class ShiftServiceUpdateConsistencyTests
{
    private const int EmployerUserId = 10;
    private const int ShiftId = 100;

    private readonly Mock<IShiftRepository> _shifts = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentAttemptRepository> _attempts = new();
    private readonly Mock<IAppDbTransaction> _transactions = new();
    private readonly Mock<INotificationDeliveryService> _notifications = new();
    private readonly ShiftService _sut;

    public ShiftServiceUpdateConsistencyTests()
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
            .Setup(s => s.ShiftRoleExistsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _shifts
            .Setup(s => s.HourlyRateExistsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _shifts
            .Setup(s =>
                s.SkillsExistAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(true);
        _shifts
            .Setup(s =>
                s.ReplaceSkillsAsync(
                    It.IsAny<int>(),
                    It.IsAny<IReadOnlyCollection<int>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);
        _shifts
            .Setup(s => s.GetHourlyRateAmountAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(100);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());
        _payments
            .Setup(p => p.UpdateAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _attempts
            .Setup(a => a.AnyByPaymentIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
    }

    [Fact]
    public async Task CapacityReduction_NoPayments_Succeeds()
    {
        var shift = DraftShift(studentsNeeded: 5);
        SetupShift(shift);
        SetupPayments();
        SetupUpdatedResponse(studentsNeeded: 3);

        var result = await _sut.UpdateAsync(EmployerUserId, ShiftId, Request(studentsNeeded: 3));

        Assert.True(result.Succeeded);
        Assert.Equal(3, shift.StudentsNeeded);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CapacityReduction_CancelledAboveNewCapacity_Succeeds()
    {
        var shift = DraftShift(studentsNeeded: 5);
        SetupShift(shift);
        SetupPayments(
            Payment(slot: 4, PaymentStatus.Cancelled),
            Payment(slot: 5, PaymentStatus.Cancelled)
        );
        SetupUpdatedResponse(studentsNeeded: 3);

        var result = await _sut.UpdateAsync(EmployerUserId, ShiftId, Request(studentsNeeded: 3));

        Assert.True(result.Succeeded);
        Assert.False(result.Conflict);
    }

    [Fact]
    public async Task CapacityReduction_PendingAboveNewCapacity_Conflicts()
    {
        var shift = DraftShift(studentsNeeded: 5);
        SetupShift(shift);
        SetupPayments(Payment(slot: 4, PaymentStatus.Pending), Payment(slot: 5, PaymentStatus.Pending));

        var result = await _sut.UpdateAsync(EmployerUserId, ShiftId, Request(studentsNeeded: 3));

        Assert.True(result.Conflict);
        Assert.Contains("4", result.Error);
        Assert.Contains("5", result.Error);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal(5, shift.StudentsNeeded);
    }

    [Fact]
    public async Task CapacityReduction_FundedAboveNewCapacity_Conflicts()
    {
        var shift = DraftShift(studentsNeeded: 5);
        SetupShift(shift);
        SetupPayments(Payment(slot: 5, PaymentStatus.Funded, paidAt: DateTime.UtcNow));

        var result = await _sut.UpdateAsync(EmployerUserId, ShiftId, Request(studentsNeeded: 3));

        Assert.True(result.Conflict);
        Assert.Contains("5", result.Error);
        Assert.Contains("non-cancelled", result.Error, StringComparison.OrdinalIgnoreCase);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CapacityIncrease_Succeeds()
    {
        var shift = DraftShift(studentsNeeded: 3);
        SetupShift(shift);
        SetupPayments(Payment(slot: 1, PaymentStatus.Pending));
        SetupUpdatedResponse(studentsNeeded: 5);

        var result = await _sut.UpdateAsync(EmployerUserId, ShiftId, Request(studentsNeeded: 5));

        Assert.True(result.Succeeded);
        Assert.Equal(5, shift.StudentsNeeded);
    }

    [Fact]
    public async Task Reprice_PendingWithoutAttempts_UpdatesAmount()
    {
        var shift = DraftShift(studentsNeeded: 2);
        var payment = Payment(slot: 1, PaymentStatus.Pending, amount: 100m);
        SetupShift(shift);
        SetupPayments(payment);
        SetupUpdatedResponse();

        // Double duration: 1.5h -> 3h at ₹100 => 300
        var result = await _sut.UpdateAsync(
            EmployerUserId,
            ShiftId,
            BuildRequest(studentsNeeded: 2, endsAt: shift.StartsAt.AddHours(3))
        );

        Assert.True(result.Succeeded);
        Assert.Equal(300.00m, payment.Amount);
        _payments.Verify(
            p => p.UpdateAsync(It.Is<Payment>(row => row.Id == payment.Id && row.Amount == 300.00m), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Reprice_CancelledWithoutAttempts_UpdatesAmount()
    {
        var shift = DraftShift(studentsNeeded: 1);
        var payment = Payment(slot: 1, PaymentStatus.Cancelled, amount: 100m);
        SetupShift(shift);
        SetupPayments(payment);
        SetupUpdatedResponse();

        var result = await _sut.UpdateAsync(
            EmployerUserId,
            ShiftId,
            BuildRequest(studentsNeeded: 1, endsAt: shift.StartsAt.AddHours(3))
        );

        Assert.True(result.Succeeded);
        Assert.Equal(300.00m, payment.Amount);
    }

    [Fact]
    public async Task Reprice_PendingWithAttempts_Conflicts_AndDoesNotSave()
    {
        var shift = DraftShift(studentsNeeded: 1);
        var payment = Payment(slot: 1, PaymentStatus.Pending, amount: 100m);
        SetupShift(shift);
        SetupPayments(payment);
        _attempts
            .Setup(a => a.AnyByPaymentIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.UpdateAsync(
            EmployerUserId,
            ShiftId,
            BuildRequest(studentsNeeded: 1, endsAt: shift.StartsAt.AddHours(3))
        );

        Assert.True(result.Conflict);
        Assert.Contains("slot 1", result.Error);
        Assert.Equal(100m, payment.Amount);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Reprice_AwaitingProviderConfirmation_Conflicts()
    {
        var shift = DraftShift(studentsNeeded: 1);
        var payment = Payment(slot: 1, PaymentStatus.AwaitingProviderConfirmation, amount: 100m);
        SetupShift(shift);
        SetupPayments(payment);

        var result = await _sut.UpdateAsync(
            EmployerUserId,
            ShiftId,
            BuildRequest(studentsNeeded: 1, endsAt: shift.StartsAt.AddHours(3))
        );

        Assert.True(result.Conflict);
        Assert.Contains("AwaitingProviderConfirmation", result.Error);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Reprice_Funded_Conflicts()
    {
        var shift = DraftShift(studentsNeeded: 1);
        var payment = Payment(slot: 1, PaymentStatus.Funded, amount: 100m, paidAt: DateTime.UtcNow);
        SetupShift(shift);
        SetupPayments(payment);

        var result = await _sut.UpdateAsync(
            EmployerUserId,
            ShiftId,
            BuildRequest(studentsNeeded: 1, endsAt: shift.StartsAt.AddHours(3))
        );

        Assert.True(result.Conflict);
        Assert.Contains("Funded", result.Error);
        Assert.Equal(100m, payment.Amount);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ScheduleChange_UpdatesSafePaymentAmounts()
    {
        var shift = DraftShift(studentsNeeded: 1);
        var payment = Payment(slot: 1, PaymentStatus.Pending, amount: 150m);
        SetupShift(shift);
        SetupPayments(payment);
        SetupUpdatedResponse();

        var result = await _sut.UpdateAsync(
            EmployerUserId,
            ShiftId,
            BuildRequest(studentsNeeded: 1, endsAt: shift.StartsAt.AddHours(2))
        );

        Assert.True(result.Succeeded);
        Assert.Equal(200.00m, payment.Amount); // 2h * 100
    }

    [Fact]
    public async Task HourlyRateChange_UpdatesSafePaymentAmounts()
    {
        var shift = DraftShift(studentsNeeded: 1);
        var payment = Payment(slot: 1, PaymentStatus.Pending, amount: 150m);
        SetupShift(shift);
        SetupPayments(payment);
        SetupUpdatedResponse();
        _shifts
            .Setup(s => s.GetHourlyRateAmountAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync(200);

        var result = await _sut.UpdateAsync(
            EmployerUserId,
            ShiftId,
            BuildRequest(studentsNeeded: 1, hourlyRateId: 99)
        );

        Assert.True(result.Succeeded);
        Assert.Equal(300.00m, payment.Amount); // 1.5h * 200
    }

    [Fact]
    public async Task InvalidCapacityUpdate_DoesNotPartiallyUpdatePayments()
    {
        var shift = DraftShift(studentsNeeded: 5);
        var pending = Payment(slot: 4, PaymentStatus.Pending, amount: 150m);
        SetupShift(shift);
        SetupPayments(pending);

        var result = await _sut.UpdateAsync(
            EmployerUserId,
            ShiftId,
            BuildRequest(studentsNeeded: 3, endsAt: shift.StartsAt.AddHours(3))
        );

        Assert.True(result.Conflict);
        Assert.Equal(5, shift.StudentsNeeded);
        Assert.Equal(150m, pending.Amount);
        _payments.Verify(p => p.UpdateAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()), Times.Never);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _shifts.Verify(
            s =>
                s.ReplaceSkillsAsync(
                    It.IsAny<int>(),
                    It.IsAny<IReadOnlyCollection<int>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task ConcurrentPaymentModification_DoesNotOverwrite_ReturnsFail()
    {
        var shift = DraftShift(studentsNeeded: 1);
        var payment = Payment(slot: 1, PaymentStatus.Pending, amount: 150m);
        SetupShift(shift);
        SetupPayments(payment);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                PaymentSaveResult.ConcurrencyConflict(new InvalidOperationException("rowversion"))
            );

        var result = await _sut.UpdateAsync(
            EmployerUserId,
            ShiftId,
            BuildRequest(studentsNeeded: 1, endsAt: shift.StartsAt.AddHours(3))
        );

        Assert.False(result.Succeeded);
        Assert.False(result.Conflict);
        Assert.Contains("modified by another request", result.Error);
    }

    private void SetupShift(Shift shift)
    {
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shift);
    }

    private void SetupPayments(params Payment[] payments)
    {
        _payments
            .Setup(p => p.ListByShiftIdAsync(ShiftId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payments.ToList());
    }

    private void SetupUpdatedResponse(int studentsNeeded = 1)
    {
        _shifts
            .Setup(s => s.GetForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ShiftResponse
                {
                    Id = ShiftId,
                    StudentsNeeded = studentsNeeded,
                    FloorStation = "A1",
                    StartsAt = DateTime.UtcNow,
                    EndsAt = DateTime.UtcNow.AddHours(1),
                    HourlyRateId = 5,
                    HourlyRateAmount = 100,
                    RadiusKm = 2,
                    Status = "Draft",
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

    private static Payment Payment(
        int slot,
        PaymentStatus status,
        decimal amount = 150m,
        DateTime? paidAt = null
    ) =>
        new()
        {
            Id = 1000 + slot,
            ShiftId = ShiftId,
            EmployerUserId = EmployerUserId,
            SlotNumber = slot,
            Amount = amount,
            Currency = "INR",
            Provider = "Razorpay",
            Status = status,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            UpdatedAt = DateTime.UtcNow.AddDays(-1),
            PaidAt = paidAt,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };

    private static SaveShiftRequest Request(int studentsNeeded) =>
        BuildRequest(studentsNeeded: studentsNeeded);

    private static SaveShiftRequest BuildRequest(
        int studentsNeeded,
        DateTime? endsAt = null,
        int hourlyRateId = 5
    )
    {
        var start = new DateTime(2026, 11, 13, 10, 0, 0, DateTimeKind.Utc);
        return new SaveShiftRequest
        {
            ShiftRoleId = 1,
            CustomRoleName = "",
            StudentsNeeded = studentsNeeded,
            FloorStation = "A1",
            StartsAt = start,
            EndsAt = endsAt ?? start.AddHours(1.5),
            IsUrgent = false,
            HourlyRateId = hourlyRateId,
            SkillIds = new List<int> { 1 },
            RadiusKm = 2,
        };
    }
}
