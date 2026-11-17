using System.Reflection;
using System.Security.Claims;
using EarnMate.Api.Controllers;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using EarnMate.Application.Validation;
using EarnMate.Domain.Entities.Payment;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace EarnMate.Api.Tests.Payments;

public class PaymentsControllerTests
{
    private readonly Mock<IPaymentService> _payments = new();
    private readonly IValidator<CreatePaymentForSlotRequest> _validator =
        new CreatePaymentForSlotRequestValidator();
    private readonly IValidator<VerifyPaymentRequest> _verifyValidator =
        new VerifyPaymentRequestValidator();

    [Fact]
    public void Controller_RequiresEmployerRole()
    {
        var attribute = typeof(PaymentsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal("Employer", attribute!.Roles);
    }

    [Fact]
    public void CreateRequest_DoesNotExposeAmountOrEmployerUserId()
    {
        var properties = typeof(CreatePaymentForSlotRequest)
            .GetProperties()
            .Select(property => property.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.DoesNotContain("Amount", properties);
        Assert.DoesNotContain("EmployerUserId", properties);
        Assert.Contains("ShiftId", properties);
        Assert.Contains("SlotNumber", properties);
    }

    [Fact]
    public async Task CreateForSlot_WithoutAuthClaim_ReturnsUnauthorized()
    {
        var controller = CreateController(employerUserId: null);

        var result = await controller.CreateForSlot(
            new CreatePaymentForSlotRequest { ShiftId = 1, SlotNumber = 1 },
            CancellationToken.None
        );

        Assert.IsType<UnauthorizedObjectResult>(result);
        _payments.Verify(
            service =>
                service.CreateForSlotAsync(
                    It.IsAny<int>(),
                    It.IsAny<CreatePaymentForSlotRequest>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task CreateForSlot_InvalidSlot_ReturnsBadRequest_FromValidator()
    {
        var controller = CreateController(employerUserId: 10);

        var result = await controller.CreateForSlot(
            new CreatePaymentForSlotRequest { ShiftId = 1, SlotNumber = 0 },
            CancellationToken.None
        );

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = Assert.IsType<ApiResponse<PaymentResponse>>(badRequest.Value);
        Assert.False(body.Success);
        Assert.Equal("Validation failed", body.Message);
        _payments.Verify(
            service =>
                service.CreateForSlotAsync(
                    It.IsAny<int>(),
                    It.IsAny<CreatePaymentForSlotRequest>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task CreateForSlot_PassesJwtEmployerUserId_NotClientValue()
    {
        var controller = CreateController(employerUserId: 42);
        _payments
            .Setup(service =>
                service.CreateForSlotAsync(
                    42,
                    It.IsAny<CreatePaymentForSlotRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                PaymentOperationResult.Ok(
                    new PaymentResponse
                    {
                        Id = 9,
                        ShiftId = 1,
                        EmployerUserId = 42,
                        SlotNumber = 1,
                        Amount = 150m,
                        Status = PaymentStatus.Pending,
                    }
                )
            );

        var result = await controller.CreateForSlot(
            new CreatePaymentForSlotRequest { ShiftId = 1, SlotNumber = 1 },
            CancellationToken.None
        );

        var created = Assert.IsType<CreatedAtActionResult>(result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        _payments.Verify(
            service =>
                service.CreateForSlotAsync(
                    42,
                    It.Is<CreatePaymentForSlotRequest>(request =>
                        request.ShiftId == 1 && request.SlotNumber == 1
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task CreateForSlot_Conflict_Returns409()
    {
        var controller = CreateController(employerUserId: 10);
        var existing = new PaymentResponse
        {
            Id = 5,
            ShiftId = 1,
            EmployerUserId = 10,
            SlotNumber = 1,
            Amount = 100m,
            Status = PaymentStatus.Pending,
        };
        _payments
            .Setup(service =>
                service.CreateForSlotAsync(
                    10,
                    It.IsAny<CreatePaymentForSlotRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                PaymentOperationResult.Conflicted(
                    "A pending payment already exists for this slot.",
                    existing
                )
            );

        var result = await controller.CreateForSlot(
            new CreatePaymentForSlotRequest { ShiftId = 1, SlotNumber = 1 },
            CancellationToken.None
        );

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var body = Assert.IsType<ApiResponse<PaymentResponse>>(conflict.Value);
        Assert.False(body.Success);
        Assert.Equal(5, body.Data!.Id);
    }

    [Fact]
    public async Task Get_WhenServiceReturnsNull_Returns404()
    {
        var controller = CreateController(employerUserId: 10);
        _payments
            .Setup(service => service.GetAsync(10, 99, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PaymentResponse?)null);

        var result = await controller.Get(99, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Get_OtherEmployerHiddenByService_Returns404()
    {
        // Ownership is enforced in PaymentService; controller must not invent a cross-tenant lookup.
        var controller = CreateController(employerUserId: 10);
        _payments
            .Setup(service => service.GetAsync(10, 7, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PaymentResponse?)null);

        var result = await controller.Get(7, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
        _payments.Verify(
            service => service.GetAsync(10, 7, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Cancel_NotFound_Returns404()
    {
        var controller = CreateController(employerUserId: 10);
        _payments
            .Setup(service => service.CancelAsync(10, 3, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentOperationResult.Missing("Payment was not found."));

        var result = await controller.Cancel(3, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Cancel_Success_Returns200()
    {
        var controller = CreateController(employerUserId: 10);
        _payments
            .Setup(service => service.CancelAsync(10, 3, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                PaymentOperationResult.Ok(
                    new PaymentResponse
                    {
                        Id = 3,
                        ShiftId = 1,
                        EmployerUserId = 10,
                        SlotNumber = 1,
                        Amount = 100m,
                        Status = PaymentStatus.Cancelled,
                    }
                )
            );

        var result = await controller.Cancel(3, CancellationToken.None);

        var ok = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
    }

    [Fact]
    public async Task ListByShift_Returns200()
    {
        var controller = CreateController(employerUserId: 10);
        _payments
            .Setup(service => service.ListByShiftAsync(10, 55, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PaymentSummary>());

        var result = await controller.ListByShift(55, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
    }

    private PaymentsController CreateController(int? employerUserId)
    {
        var controller = new PaymentsController(
            _payments.Object,
            _validator,
            _verifyValidator
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = employerUserId is null
                        ? new ClaimsPrincipal(new ClaimsIdentity())
                        : new ClaimsPrincipal(
                            new ClaimsIdentity(
                                new[]
                                {
                                    new Claim(
                                        ClaimTypes.NameIdentifier,
                                        employerUserId.Value.ToString()
                                    ),
                                    new Claim(ClaimTypes.Role, "Employer"),
                                },
                                authenticationType: "Test"
                            )
                        ),
                },
            },
        };

        return controller;
    }
}
