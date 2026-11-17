using EarnMate.Application.Auth;
using EarnMate.Application.Candidates;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Application.Tests.Candidates;

public class CandidateListServiceHireAllocationTests
{
    private const int EmployerUserId = 10;
    private const int OtherEmployerUserId = 99;
    private const int ApplicationId = 500;
    private const int OtherApplicationId = 501;
    private const int ShiftId = 100;
    private const int StudentUserId = 20;
    private const int OtherStudentUserId = 21;

    private readonly Mock<ICandidateListRepository> _candidates = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IAppDbTransaction> _transactions = new();
    private readonly Mock<ICheckInTokenProtector> _tokens = new();
    private readonly Mock<INotificationDeliveryService> _notifications = new();
    private readonly CandidateListService _sut;

    public CandidateListServiceHireAllocationTests()
    {
        _transactions
            .Setup(t =>
                t.ExecuteSerializableAsync(
                    It.IsAny<Func<CancellationToken, Task<CandidateHireResult>>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns<Func<CancellationToken, Task<CandidateHireResult>>, CancellationToken>(
                (operation, ct) => operation(ct)
            );

        _sut = new CandidateListService(
            _candidates.Object,
            _payments.Object,
            _transactions.Object,
            _tokens.Object,
            _notifications.Object,
            NullLogger<CandidateListService>.Instance
        );

        _candidates
            .Setup(c =>
                c.GetForEmployerAsync(EmployerUserId, ApplicationId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new CandidateDetail
                {
                    Id = ApplicationId,
                    StudentUserId = StudentUserId,
                    FullName = "Student",
                    RoleName = "Barista",
                    ShiftId = ShiftId,
                    StatusName = "accepted",
                    AcceptedAt = DateTime.UtcNow,
                }
            );

        _notifications
            .Setup(n =>
                n.DeliverToUserAsync(
                    It.IsAny<int>(),
                    It.IsAny<CreateNotificationRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((NotificationRealtimeDto?)null);
    }

    [Fact]
    public async Task Hire_OneAvailableFundedSlot_Succeeds()
    {
        SetupHireableContext(studentsNeeded: 1);
        SetupPayments(FundedUnassigned(1));
        SetupAllocate(9001, 1, 150m);
        SetupMarkHired(true);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(1, result.Updated);
        Assert.Equal(1, result.SlotNumber);
        Assert.Equal(9001, result.PaymentId);
        Assert.Equal(StudentUserId, result.StudentUserId);
        Assert.Equal(ShiftId, result.ShiftId);
        Assert.Equal(ApplicationId, result.ApplicationId);
    }

    [Fact]
    public async Task Hire_LowestAvailableSlotAllocatedFirst()
    {
        SetupHireableContext(studentsNeeded: 3);
        SetupPayments(
            FundedAssigned(1, OtherStudentUserId, OtherApplicationId),
            FundedUnassigned(2),
            FundedUnassigned(3)
        );
        SetupAllocate(9002, 2, 150m);
        SetupMarkHired(true);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(1, result.Updated);
        Assert.Equal(2, result.SlotNumber);
        Assert.Equal(9002, result.PaymentId);
        _payments.Verify(
            p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    ShiftId,
                    3,
                    StudentUserId,
                    ApplicationId,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.AwaitingProviderConfirmation)]
    [InlineData(PaymentStatus.Cancelled)]
    [InlineData(PaymentStatus.PartiallyRefunded)]
    [InlineData(PaymentStatus.Refunded)]
    public async Task Hire_NonFundedStatus_NotAllocated_Blocks(PaymentStatus status)
    {
        SetupHireableContext(studentsNeeded: 1);
        SetupPayments(Payment(1, status, paidAt: DateTime.UtcNow));
        _payments
            .Setup(p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    ShiftId,
                    1,
                    StudentUserId,
                    ApplicationId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((AllocatedPaymentSlot?)null);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(5, result.Updated);
        Assert.True(result.IsConflict);
        _candidates.Verify(
            c => c.TryMarkApplicationHiredAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Hire_FundedWithoutPaidAt_Blocks()
    {
        SetupHireableContext(studentsNeeded: 1);
        SetupPayments(Payment(1, PaymentStatus.Funded, paidAt: null));
        _payments
            .Setup(p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((AllocatedPaymentSlot?)null);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(5, result.Updated);
    }

    [Fact]
    public async Task Hire_AlreadyAssignedPayment_NotUsed_BlocksWhenNoOther()
    {
        SetupHireableContext(studentsNeeded: 1);
        SetupPayments(FundedAssigned(1, OtherStudentUserId, OtherApplicationId));
        _payments
            .Setup(p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((AllocatedPaymentSlot?)null);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(5, result.Updated);
    }

    [Fact]
    public async Task Hire_OutOfCapacityPayment_NotAllocated()
    {
        SetupHireableContext(studentsNeeded: 1);
        SetupPayments(FundedUnassigned(slot: 2));
        _payments
            .Setup(p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    ShiftId,
                    1,
                    StudentUserId,
                    ApplicationId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((AllocatedPaymentSlot?)null);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(5, result.Updated);
    }

    [Fact]
    public async Task Hire_NoAvailableFundedSlot_Blocks()
    {
        SetupHireableContext(studentsNeeded: 2);
        SetupPayments();
        _payments
            .Setup(p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((AllocatedPaymentSlot?)null);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(5, result.Updated);
        Assert.Contains("funded", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Hire_DuplicateApplicationAlreadyHired_Rejected()
    {
        var context = HireableContext(1);
        context = new HireLockContext
        {
            ApplicationId = context.ApplicationId,
            ShiftId = context.ShiftId,
            StudentUserId = context.StudentUserId,
            ApplicationStatus = 4,
            AcceptedAt = context.AcceptedAt,
            StudentsNeeded = context.StudentsNeeded,
            ShiftStatus = context.ShiftStatus,
            StartsAt = context.StartsAt,
            EndsAt = context.EndsAt,
            HourlyRateAmount = context.HourlyRateAmount,
        };
        SetupContext(context);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(6, result.Updated);
        Assert.True(result.IsConflict);
        _payments.Verify(
            p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Hire_StudentAlreadyHiredOnShift_Rejected()
    {
        SetupHireableContext(studentsNeeded: 2);
        _candidates
            .Setup(c =>
                c.IsStudentHiredOnShiftAsync(ShiftId, StudentUserId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(true);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(7, result.Updated);
    }

    [Fact]
    public async Task Hire_StudentAlreadyHasPaymentOnShift_Rejected()
    {
        SetupHireableContext(studentsNeeded: 2);
        SetupPayments(FundedAssigned(1, StudentUserId, OtherApplicationId), FundedUnassigned(2));

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(7, result.Updated);
        _payments.Verify(
            p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Hire_WrongEmployer_NotFound()
    {
        _candidates
            .Setup(c =>
                c.GetHireLockContextAsync(
                    OtherEmployerUserId,
                    ApplicationId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((HireLockContext?)null);
        _candidates
            .Setup(c =>
                c.GetForEmployerAsync(
                    OtherEmployerUserId,
                    ApplicationId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((CandidateDetail?)null);

        var result = await _sut.HireAsync(OtherEmployerUserId, ApplicationId);

        Assert.Equal(0, result.Updated);
    }

    [Fact]
    public async Task Hire_ApplicationMarkFails_RollsBackViaException_MapsConflict()
    {
        SetupHireableContext(studentsNeeded: 1);
        SetupPayments(FundedUnassigned(1));
        SetupAllocate(9001, 1, 150m);
        SetupMarkHired(false);

        // Passthrough transaction throws from inside; service catches and maps.
        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(8, result.Updated);
        Assert.True(result.IsConflict);
    }

    [Fact]
    public async Task Hire_AllocateFailsAfterValidation_DoesNotMarkHired()
    {
        SetupHireableContext(studentsNeeded: 1);
        SetupPayments(FundedUnassigned(1));
        _payments
            .Setup(p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((AllocatedPaymentSlot?)null);

        var result = await _sut.HireAsync(EmployerUserId, ApplicationId);

        Assert.Equal(5, result.Updated);
        _candidates.Verify(
            c => c.TryMarkApplicationHiredAsync(ApplicationId, It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    private void SetupHireableContext(int studentsNeeded)
    {
        SetupContext(HireableContext(studentsNeeded));
        _candidates
            .Setup(c =>
                c.IsStudentHiredOnShiftAsync(ShiftId, StudentUserId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(false);
        _candidates
            .Setup(c => c.CountHiredApplicationsForShiftAsync(ShiftId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
    }

    private void SetupContext(HireLockContext context)
    {
        _candidates
            .Setup(c =>
                c.GetHireLockContextAsync(
                    EmployerUserId,
                    ApplicationId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(context);
    }

    private void SetupPayments(params Payment[] payments)
    {
        _payments
            .Setup(p => p.ListByShiftIdForUpdateAsync(ShiftId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payments.ToList());
    }

    private void SetupAllocate(int paymentId, int slotNumber, decimal amount)
    {
        _payments
            .Setup(p =>
                p.TryAllocateLowestAvailableFundedSlotAsync(
                    ShiftId,
                    It.IsAny<int>(),
                    StudentUserId,
                    ApplicationId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new AllocatedPaymentSlot
                {
                    PaymentId = paymentId,
                    SlotNumber = slotNumber,
                    Amount = amount,
                }
            );
    }

    private void SetupMarkHired(bool success)
    {
        _candidates
            .Setup(c => c.TryMarkApplicationHiredAsync(ApplicationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(success);
    }

    private static HireLockContext HireableContext(int studentsNeeded)
    {
        var start = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
        return new HireLockContext
        {
            ApplicationId = ApplicationId,
            ShiftId = ShiftId,
            StudentUserId = StudentUserId,
            ApplicationStatus = 6,
            AcceptedAt = start.AddDays(-1),
            StudentsNeeded = studentsNeeded,
            ShiftStatus = (int)ShiftStatus.Published,
            StartsAt = start,
            EndsAt = start.AddHours(2),
            HourlyRateAmount = 100,
        };
    }

    private static Payment FundedUnassigned(int slot) =>
        Payment(slot, PaymentStatus.Funded, paidAt: DateTime.UtcNow);

    private static Payment FundedAssigned(int slot, int studentUserId, int applicationId)
    {
        var payment = Payment(slot, PaymentStatus.Funded, paidAt: DateTime.UtcNow);
        payment.StudentUserId = studentUserId;
        payment.ApplicationId = applicationId;
        return payment;
    }

    private static Payment Payment(int slot, PaymentStatus status, DateTime? paidAt) =>
        new()
        {
            Id = 8000 + slot,
            ShiftId = ShiftId,
            EmployerUserId = EmployerUserId,
            SlotNumber = slot,
            Amount = 150m,
            Currency = "INR",
            Provider = "Razorpay",
            Status = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            PaidAt = paidAt,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };
}
