using System.Reflection;
using System.Security.Claims;
using EarnMate.Api.Controllers;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace EarnMate.Api.Tests.Payments;

public class AdminTransfersControllerTests
{
    private readonly Mock<ITransferService> _transfers = new();

    [Fact]
    public void Controller_RequiresAdminRole()
    {
        var attribute = typeof(AdminTransfersController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal("Admin", attribute!.Roles);
    }

    [Fact]
    public async Task Create_WhenFeatureDisabled_Returns503()
    {
        var controller = CreateController();
        controller.ControllerContext.HttpContext.Request.Headers["Idempotency-Key"] =
            "admin-xfer-001";
        _transfers
            .Setup(t =>
                t.CreateAsync(45, "admin-xfer-001", true, It.IsAny<CancellationToken>())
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
    public async Task Create_WithoutIdempotencyKey_Returns400()
    {
        var controller = CreateController();
        var result = await controller.Create(
            new CreateTransferRequest { PaymentId = 45 },
            CancellationToken.None
        );
        Assert.IsType<BadRequestObjectResult>(result);
    }

    private AdminTransfersController CreateController()
    {
        return new AdminTransfersController(_transfers.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                                new Claim(ClaimTypes.NameIdentifier, "1"),
                                new Claim(ClaimTypes.Role, "Admin"),
                            },
                            authenticationType: "Test"
                        )
                    ),
                },
            },
        };
    }
}
