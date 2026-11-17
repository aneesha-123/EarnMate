using System.Reflection;
using System.Security.Claims;
using EarnMate.Api.Controllers;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using EarnMate.Application.Students;
using EarnMate.Application.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace EarnMate.Api.Tests.Payments;

public class StudentPayoutAuthorizationTests
{
    [Fact]
    public void StudentsController_RequiresStudentRole()
    {
        var attribute = typeof(StudentsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal("Student", attribute!.Roles);
    }

    [Fact]
    public void PaymentPayoutController_AllowsEmployerStudentAdmin()
    {
        var attribute = typeof(PaymentPayoutController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal("Employer,Student,Admin", attribute!.Roles);
    }

    [Fact]
    public async Task GetTransfer_Returns404_WhenNotOwned()
    {
        var transfers = new Mock<ITransferService>();
        transfers
            .Setup(t => t.GetForStudentAsync(20, 9, It.IsAny<CancellationToken>()))
            .ReturnsAsync((TransferResponse?)null);

        var controller = CreateStudentsController(transfers: transfers.Object);

        var result = await controller.GetTransfer(9, CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetPaymentAccount_UsesAuthenticatedStudentUserIdOnly()
    {
        var accounts = new Mock<IStudentPaymentAccountService>();
        accounts
            .Setup(a => a.GetMyAccountAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new StudentPaymentAccountResponse
                {
                    AccountId = 5,
                    Provider = "Razorpay",
                    AccountStatus = "Active",
                    IsReadyForPayout = true,
                    Message = "Payout account is active.",
                }
            );

        var controller = CreateStudentsController(accounts: accounts.Object);
        var result = await controller.GetPaymentAccount(CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        accounts.Verify(
            a => a.GetMyAccountAsync(20, It.IsAny<CancellationToken>()),
            Times.Once
        );
        accounts.Verify(
            a => a.GetMyAccountAsync(It.Is<int>(id => id != 20), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Onboarding_WhenDisabled_Returns503()
    {
        var accounts = new Mock<IStudentPaymentAccountService>();
        accounts
            .Setup(a =>
                a.StartOnboardingAsync(
                    20,
                    It.IsAny<StudentPayoutOnboardingRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                StudentPayoutOnboardingResult.Disabled("Provider payout-account onboarding is disabled.")
            );

        var controller = CreateStudentsController(accounts: accounts.Object);
        var result = await controller.RequestPaymentAccountOnboarding(
            new StudentPayoutOnboardingRequest
            {
                LegalName = "Ada Student",
                Email = "ada@example.com",
                Phone = "9876543210",
                SettlementMethod = "bank_account",
                BankAccountNumber = "123456789012",
                BankIfsc = "HDFC0000317",
                TncAccepted = true,
                ConfirmSubmission = true,
            },
            CancellationToken.None
        );

        var status = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status.StatusCode);
    }

    [Fact]
    public async Task Onboarding_Unauthenticated_Returns401()
    {
        var controller = CreateStudentsController();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) },
        };

        var result = await controller.RequestPaymentAccountOnboarding(
            new StudentPayoutOnboardingRequest(),
            CancellationToken.None
        );
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Onboarding_UsesJwtStudentId_NeverClientStudentId()
    {
        var accounts = new Mock<IStudentPaymentAccountService>();
        accounts
            .Setup(a =>
                a.StartOnboardingAsync(
                    20,
                    It.IsAny<StudentPayoutOnboardingRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                StudentPayoutOnboardingResult.Ok(
                    new StudentPaymentAccountResponse
                    {
                        AccountId = 1,
                        AccountStatus = "PendingActivation",
                        Message = "ok",
                    }
                )
            );

        var controller = CreateStudentsController(accounts: accounts.Object);
        await controller.RequestPaymentAccountOnboarding(
            new StudentPayoutOnboardingRequest
            {
                LegalName = "Ada Student",
                Email = "ada@example.com",
                Phone = "9876543210",
                SettlementMethod = "bank_account",
                BankAccountNumber = "123456789012",
                BankIfsc = "HDFC0000317",
                TncAccepted = true,
                ConfirmSubmission = true,
            },
            CancellationToken.None
        );

        accounts.Verify(
            a =>
                a.StartOnboardingAsync(
                    20,
                    It.IsAny<StudentPayoutOnboardingRequest>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    private static StudentsController CreateStudentsController(
        IStudentPaymentAccountService? accounts = null,
        ITransferService? transfers = null
    )
    {
        return new StudentsController(
            new Mock<IStudentService>().Object,
            new Mock<IStudentApplicationService>().Object,
            accounts ?? new Mock<IStudentPaymentAccountService>().Object,
            transfers ?? new Mock<ITransferService>().Object,
            new UpdateStudentProfileRequestValidator()
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                                new Claim(ClaimTypes.NameIdentifier, "20"),
                                new Claim(ClaimTypes.Role, "Student"),
                            },
                            "Test"
                        )
                    ),
                },
            },
        };
    }
}
