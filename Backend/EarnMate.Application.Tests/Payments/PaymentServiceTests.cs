using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Application.Tests.Payments;

public class PaymentServiceTests
{
    private const int EmployerUserId = 10;
    private const int ShiftId = 100;

    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentAttemptRepository> _attempts = new();
    private readonly Mock<IShiftRepository> _shifts = new();
    private readonly Mock<IPaymentProvider> _provider = new();
    private readonly PaymentService _sut;

    public PaymentServiceTests()
    {
        _provider.SetupGet(p => p.ProviderName).Returns("Razorpay");
        _provider.SetupGet(p => p.PublicKeyId).Returns("rzp_test_public");
        var confirmation = new PaymentConfirmationService(
            _payments.Object,
            _attempts.Object,
            _provider.Object,
            NullLogger<PaymentConfirmationService>.Instance
        );
        _sut = new PaymentService(
            _payments.Object,
            _attempts.Object,
            _shifts.Object,
            _provider.Object,
            confirmation,
            NullLogger<PaymentService>.Instance
        );
    }

    [Fact]
    public async Task CreateForSlotAsync_ValidDraft_CreatesPendingPayment()
    {
        var shift = DraftShift();
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shift);
        _shifts
            .Setup(s => s.GetHourlyRateAmountAsync(shift.HourlyRateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(100);
        _payments
            .Setup(p => p.GetByShiftAndSlotAsync(ShiftId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);
        _payments
            .Setup(p => p.AddAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback<Payment, CancellationToken>((payment, _) => payment.Id = 501);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal(501, result.Data!.Id);
        Assert.Equal(PaymentStatus.Pending, result.Data.Status);
        Assert.Null(result.Data.StudentUserId);
        Assert.Null(result.Data.ApplicationId);
        Assert.Equal(150.00m, result.Data.Amount); // 1.5h * 100
        Assert.Equal("Razorpay", result.Data.Provider);
        _payments.Verify(
            p =>
                p.AddAsync(
                    It.Is<Payment>(payment =>
                        payment.Status == PaymentStatus.Pending
                        && payment.StudentUserId == null
                        && payment.ApplicationId == null
                        && payment.Amount == 150.00m
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task CreateForSlotAsync_ShiftNotFound_ReturnsMissing()
    {
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Shift?)null);

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.False(result.Succeeded);
        Assert.True(result.NotFound);
        Assert.Equal("Shift was not found.", result.Error);
    }

    [Fact]
    public async Task CreateForSlotAsync_EmployerDoesNotOwnShift_ReturnsMissing()
    {
        // FindForEmployerAsync returns null when ownership fails — same path as not found.
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Shift?)null);

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.True(result.NotFound);
        _payments.Verify(
            p => p.AddAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task CreateForSlotAsync_PublishedShift_Rejected()
    {
        var shift = DraftShift();
        shift.Status = ShiftStatus.Published;
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shift);

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.False(result.Succeeded);
        Assert.Equal("Payments can only be created for draft shifts.", result.Error);
    }

    [Fact]
    public async Task CreateForSlotAsync_InvalidSlotNumber_Rejected()
    {
        var shift = DraftShift();
        shift.StudentsNeeded = 2;
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shift);

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 3 }
        );

        Assert.Equal("Slot number is outside shift capacity.", result.Error);
    }

    [Fact]
    public async Task CreateForSlotAsync_InvalidDuration_Rejected()
    {
        var shift = DraftShift();
        shift.EndsAt = shift.StartsAt;
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shift);
        _shifts
            .Setup(s => s.GetHourlyRateAmountAsync(shift.HourlyRateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(100);

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.Equal("Shift end must be after the start.", result.Error);
    }

    [Fact]
    public async Task CreateForSlotAsync_InvalidHourlyRate_Rejected()
    {
        var shift = DraftShift();
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shift);
        _shifts
            .Setup(s => s.GetHourlyRateAmountAsync(shift.HourlyRateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.Equal("Hourly rate was not found.", result.Error);
    }

    [Fact]
    public async Task CreateForSlotAsync_DuplicatePending_ReturnsConflict()
    {
        var shift = DraftShift();
        var existing = ExistingPayment(PaymentStatus.Pending);
        SetupCreateLookups(shift);
        _payments
            .Setup(p => p.GetByShiftAndSlotAsync(ShiftId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.True(result.Conflict);
        Assert.Equal("A pending payment already exists for this slot.", result.Error);
        Assert.Equal(existing.Id, result.Data!.Id);
    }

    [Fact]
    public async Task CancelAsync_Pending_Cancels()
    {
        var payment = ExistingPayment(PaymentStatus.Pending);
        payment.PaidAt = null;
        _payments
            .Setup(p => p.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PaymentAttempt>());
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.CancelAsync(EmployerUserId, payment.Id);

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Cancelled, result.Data!.Status);
        Assert.Equal(PaymentStatus.Cancelled, payment.Status);
    }

    [Fact]
    public async Task CancelAsync_PendingWithCreatedAttempt_Conflicted()
    {
        var payment = ExistingPayment(PaymentStatus.Pending);
        payment.PaidAt = null;
        _payments
            .Setup(p => p.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new[]
                {
                    new PaymentAttempt
                    {
                        Id = 1,
                        PaymentId = payment.Id,
                        AttemptNumber = 1,
                        Status = PaymentAttemptStatus.Created,
                        Provider = "Razorpay",
                        IdempotencyKey = "k1",
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    },
                }
            );

        var result = await _sut.CancelAsync(EmployerUserId, payment.Id);

        Assert.True(result.Conflict);
        Assert.Contains("unresolved", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CancelAsync_PendingWithPendingAttempt_Conflicted()
    {
        var payment = ExistingPayment(PaymentStatus.Pending);
        payment.PaidAt = null;
        _payments
            .Setup(p => p.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new[]
                {
                    new PaymentAttempt
                    {
                        Id = 2,
                        PaymentId = payment.Id,
                        AttemptNumber = 1,
                        Status = PaymentAttemptStatus.Pending,
                        ProviderOrderId = "order_x",
                        Provider = "Razorpay",
                        IdempotencyKey = "k2",
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    },
                }
            );

        var result = await _sut.CancelAsync(EmployerUserId, payment.Id);

        Assert.True(result.Conflict);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CancelAsync_PendingWithTimedOutAttempt_Conflicted()
    {
        var payment = ExistingPayment(PaymentStatus.Pending);
        payment.PaidAt = null;
        _payments
            .Setup(p => p.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new[]
                {
                    new PaymentAttempt
                    {
                        Id = 3,
                        PaymentId = payment.Id,
                        AttemptNumber = 1,
                        Status = PaymentAttemptStatus.TimedOut,
                        Provider = "Razorpay",
                        IdempotencyKey = "k3",
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    },
                }
            );

        var result = await _sut.CancelAsync(EmployerUserId, payment.Id);

        Assert.True(result.Conflict);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CancelAsync_PendingWithOnlyFailedAttempt_Cancels()
    {
        var payment = ExistingPayment(PaymentStatus.Pending);
        payment.PaidAt = null;
        _payments
            .Setup(p => p.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new[]
                {
                    new PaymentAttempt
                    {
                        Id = 4,
                        PaymentId = payment.Id,
                        AttemptNumber = 1,
                        Status = PaymentAttemptStatus.Failed,
                        Provider = "Razorpay",
                        IdempotencyKey = "k4",
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    },
                }
            );
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.CancelAsync(EmployerUserId, payment.Id);

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Cancelled, payment.Status);
    }

    [Fact]
    public async Task CancelAsync_AlreadyCancelled_IsIdempotent()
    {
        var payment = ExistingPayment(PaymentStatus.Cancelled);
        _payments
            .Setup(p => p.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        var result = await _sut.CancelAsync(EmployerUserId, payment.Id);

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Cancelled, result.Data!.Status);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _attempts.Verify(
            a => a.ListByPaymentIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task CreateForSlotAsync_ReactivateCancelledWithoutAttempts_Succeeds()
    {
        var shift = DraftShift();
        var existing = ExistingPayment(PaymentStatus.Cancelled);
        existing.PaidAt = null;
        SetupCreateLookups(shift);
        _payments
            .Setup(p => p.GetByShiftAndSlotAsync(ShiftId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(existing.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PaymentAttempt>());
        _payments
            .Setup(p => p.UpdateAsync(existing, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.True(result.Succeeded);
        Assert.Equal(existing.Id, result.Data!.Id);
        Assert.Equal(PaymentStatus.Pending, result.Data.Status);
        Assert.Equal(150.00m, result.Data.Amount);
        _payments.Verify(p => p.AddAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateForSlotAsync_ReactivateWhenAttemptsExist_Rejected()
    {
        var shift = DraftShift();
        var existing = ExistingPayment(PaymentStatus.Cancelled);
        SetupCreateLookups(shift);
        _payments
            .Setup(p => p.GetByShiftAndSlotAsync(ShiftId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(existing.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new List<PaymentAttempt>
                {
                    new() { Id = 1, PaymentId = existing.Id, AttemptNumber = 1 },
                }
            );

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.False(result.Succeeded);
        Assert.Contains("payment attempts already exist", result.Error);
    }

    [Fact]
    public async Task CreateForSlotAsync_FailedPayment_CannotReactivate()
    {
        var shift = DraftShift();
        var existing = ExistingPayment(PaymentStatus.Failed);
        SetupCreateLookups(shift);
        _payments
            .Setup(p => p.GetByShiftAndSlotAsync(ShiftId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest { ShiftId = ShiftId, SlotNumber = 1 }
        );

        Assert.True(result.Conflict);
        Assert.Equal(
            "A failed payment already exists for this slot and cannot be reactivated this way.",
            result.Error
        );
        _payments.Verify(p => p.UpdateAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CancelAsync_Funded_Rejected()
    {
        var payment = ExistingPayment(PaymentStatus.Funded);
        payment.PaidAt = DateTime.UtcNow;
        _payments
            .Setup(p => p.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        var result = await _sut.CancelAsync(EmployerUserId, payment.Id);

        Assert.False(result.Succeeded);
        Assert.Equal("A funded payment cannot be cancelled.", result.Error);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CancelAsync_PendingWithPaidAt_Rejected()
    {
        var payment = ExistingPayment(PaymentStatus.Pending);
        payment.PaidAt = DateTime.UtcNow;
        _payments
            .Setup(p => p.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        var result = await _sut.CancelAsync(EmployerUserId, payment.Id);

        Assert.False(result.Succeeded);
        Assert.Contains("PaidAt is set", result.Error);
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateForSlotAsync_ProviderTooLong_Rejected()
    {
        var shift = DraftShift();
        SetupCreateLookups(shift);
        _payments
            .Setup(p => p.GetByShiftAndSlotAsync(ShiftId, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);

        var result = await _sut.CreateForSlotAsync(
            EmployerUserId,
            new CreatePaymentForSlotRequest
            {
                ShiftId = ShiftId,
                SlotNumber = 1,
                Provider = new string('x', 51),
            }
        );

        Assert.Equal("Provider must be at most 50 characters.", result.Error);
        _payments.Verify(p => p.AddAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private void SetupCreateLookups(Shift shift)
    {
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shift);
        _shifts
            .Setup(s => s.GetHourlyRateAmountAsync(shift.HourlyRateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(100);
    }

    private static Shift DraftShift()
    {
        var start = new DateTime(2026, 11, 13, 10, 0, 0, DateTimeKind.Utc);
        return new Shift
        {
            Id = ShiftId,
            EmployerUserId = EmployerUserId,
            StudentsNeeded = 3,
            HourlyRateId = 5,
            StartsAt = start,
            EndsAt = start.AddHours(1.5),
            Status = ShiftStatus.Draft,
            FloorStation = "A1",
        };
    }

    private static Payment ExistingPayment(PaymentStatus status) =>
        new()
        {
            Id = 77,
            ShiftId = ShiftId,
            EmployerUserId = EmployerUserId,
            SlotNumber = 1,
            Amount = 100m,
            Currency = "INR",
            Provider = "Razorpay",
            Status = status,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            UpdatedAt = DateTime.UtcNow.AddDays(-1),
            PaidAt = status == PaymentStatus.Funded ? DateTime.UtcNow.AddHours(-1) : null,
        };
}
