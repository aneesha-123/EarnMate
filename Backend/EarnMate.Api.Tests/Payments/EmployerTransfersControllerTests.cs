using System.Reflection;
using System.Security.Claims;
using EarnMate.Api.Controllers;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace EarnMate.Api.Tests.Payments;

public class EmployerTransfersControllerTests
{
    private readonly Mock<ITransferService> _transfers = new();

    [Fact]
    public void Controller_RequiresEmployerRole()
    {
        var attribute = typeof(EmployerTransfersController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal("Employer", attribute!.Roles);
    }

    [Fact]
    public async Task Create_WhenFeatureDisabled_Returns503()
    {
        var controller = CreateController(employerUserId: 10);
        controller.ControllerContext.HttpContext.Request.Headers["Idempotency-Key"] =
            "emp-xfer-001";
        _transfers
            .Setup(t =>
                t.CreateForEmployerAsync(10, 45, "emp-xfer-001", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(TransferOperationResult.Disabled("Student transfers are disabled."));

        var result = await controller.Create(
            new CreateTransferRequest { PaymentId = 45 },
            CancellationToken.None
        );

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, objectResult.StatusCode);
    }

    [Fact]
    public async Task Create_WhenNotOwner_Returns404()
    {
        var controller = CreateController(employerUserId: 10);
        controller.ControllerContext.HttpContext.Request.Headers["Idempotency-Key"] =
            "emp-xfer-002";
        _transfers
            .Setup(t =>
                t.CreateForEmployerAsync(10, 45, "emp-xfer-002", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(TransferOperationResult.Missing("Payment was not found for this employer."));

        var result = await controller.Create(
            new CreateTransferRequest { PaymentId = 45 },
            CancellationToken.None
        );

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Create_WithoutIdempotencyKey_Returns400()
    {
        var controller = CreateController(employerUserId: 10);
        var result = await controller.Create(
            new CreateTransferRequest { PaymentId = 45 },
            CancellationToken.None
        );
        Assert.IsType<BadRequestObjectResult>(result);
    }

    private EmployerTransfersController CreateController(int employerUserId)
    {
        return new EmployerTransfersController(_transfers.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                                new Claim(ClaimTypes.NameIdentifier, employerUserId.ToString()),
                                new Claim(ClaimTypes.Role, "Employer"),
                            },
                            authenticationType: "Test"
                        )
                    ),
                },
            },
        };
    }
}
