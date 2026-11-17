using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Options;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace EarnMate.Application.Tests.Payments;

public class StudentPaymentAccountServiceTests
{
    private const int StudentUserId = 20;

    private readonly Mock<IStudentPaymentAccountRepository> _accounts = new();
    private readonly Mock<IRazorpayRouteAccountClient> _route = new();
    private readonly Mock<IPaymentProvider> _provider = new();
    private RazorpayRouteOptions _routeOptions = new() { Enabled = false };

    private StudentPaymentAccountService CreateSut(bool routeEnabled = false, bool routeConfigured = false)
    {
        _routeOptions = new RazorpayRouteOptions { Enabled = routeEnabled };
        _provider.SetupGet(p => p.ProviderName).Returns("Razorpay");
        _route.SetupGet(r => r.IsConfigured).Returns(routeConfigured);
        return new StudentPaymentAccountService(
            _accounts.Object,
            _route.Object,
            _provider.Object,
            Microsoft.Extensions.Options.Options.Create(_routeOptions),
            NullLogger<StudentPaymentAccountService>.Instance
        );
    }

    private static StudentPayoutOnboardingRequest ValidRequest() =>
        new()
        {
            LegalName = "Ada Student",
            Email = "ada@example.com",
            Phone = "9876543210",
            SettlementMethod = "bank_account",
            BankAccountNumber = "123456789012",
            BankIfsc = "HDFC0000317",
            BankBeneficiaryName = "Ada Student",
            TncAccepted = true,
            ConfirmSubmission = true,
        };

    [Fact]
    public async Task GetMyAccount_WhenMissing_ReturnsNotLinkedWithoutCreatingRow()
    {
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((StudentPaymentAccount?)null);

        var sut = CreateSut();
        var result = await sut.GetMyAccountAsync(StudentUserId);

        Assert.Null(result.AccountId);
        Assert.False(result.IsReadyForPayout);
        Assert.False(result.OnboardingEnabled);
        _accounts.Verify(
            a => a.AddAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task E_ProviderOnboardingUnavailable_DoesNotCreateAccount()
    {
        var sut = CreateSut(routeEnabled: false);
        var result = await sut.StartOnboardingAsync(StudentUserId, ValidRequest());

        Assert.True(result.FeatureDisabled);
        Assert.False(result.Succeeded);
        _route.Verify(
            r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _accounts.Verify(
            a => a.AddAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task A_StudentCanInitiateOnboarding_WhenRouteEnabled()
    {
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((StudentPaymentAccount?)null);
        _route
            .Setup(r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProviderLinkedAccountCreateResult
                {
                    Succeeded = true,
                    Account = new ProviderLinkedAccountDetails
                    {
                        ProviderAccountId = "acc_TEST123456",
                        ReferenceId = "ref_1",
                        AccountStatus = "created",
                        ProductActivationStatus = "under_review",
                        ProviderProductId = "acc_prd_1",
                    },
                }
            );

        StudentPaymentAccount? saved = null;
        _accounts
            .Setup(a => a.AddAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()))
            .Callback<StudentPaymentAccount, CancellationToken>((row, _) =>
            {
                row.Id = 11;
                saved = row;
            })
            .Returns(Task.CompletedTask);
        _accounts
            .Setup(a => a.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.StartOnboardingAsync(StudentUserId, ValidRequest());

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal(11, result.Data!.AccountId);
        Assert.Equal("PendingActivation", result.Data.AccountStatus);
        Assert.False(result.Data.IsReadyForPayout);
        Assert.NotNull(saved);
        Assert.Equal("acc_TEST123456", saved!.ProviderAccountId);
        Assert.Equal(StudentUserId, saved.StudentUserId);
    }

    [Fact]
    public async Task C_DuplicateOnboarding_ReturnsConflict()
    {
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new StudentPaymentAccount
                {
                    Id = 6,
                    StudentUserId = StudentUserId,
                    Provider = "Razorpay",
                    ProviderAccountId = "acc_pending",
                    AccountStatus = StudentPaymentAccountStatus.PendingActivation,
                    IsCurrent = true,
                }
            );

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.StartOnboardingAsync(StudentUserId, ValidRequest());

        Assert.True(result.Conflict);
        _route.Verify(
            r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task D_ExistingActiveAccount_ReturnsConflict()
    {
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new StudentPaymentAccount
                {
                    Id = 5,
                    StudentUserId = StudentUserId,
                    Provider = "Razorpay",
                    ProviderAccountId = "acc_active",
                    AccountStatus = StudentPaymentAccountStatus.Active,
                    IsCurrent = true,
                }
            );

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.StartOnboardingAsync(StudentUserId, ValidRequest());

        Assert.True(result.Conflict);
        Assert.Contains("active", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task F_ProviderRejectsAccount_MapsRejected()
    {
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((StudentPaymentAccount?)null);
        _route
            .Setup(r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProviderLinkedAccountCreateResult
                {
                    Succeeded = true,
                    Account = new ProviderLinkedAccountDetails
                    {
                        ProviderAccountId = "acc_rej",
                        ProductActivationStatus = "needs_clarification",
                    },
                }
            );
        _accounts
            .Setup(a => a.AddAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()))
            .Callback<StudentPaymentAccount, CancellationToken>((row, _) => row.Id = 9)
            .Returns(Task.CompletedTask);
        _accounts.Setup(a => a.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.StartOnboardingAsync(StudentUserId, ValidRequest());

        Assert.True(result.Succeeded);
        Assert.Equal("Rejected", result.Data!.AccountStatus);
        Assert.False(result.Data.IsReadyForPayout);
    }

    [Fact]
    public async Task G_ProviderReturnsPendingVerification()
    {
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((StudentPaymentAccount?)null);
        _route
            .Setup(r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProviderLinkedAccountCreateResult
                {
                    Succeeded = true,
                    Account = new ProviderLinkedAccountDetails
                    {
                        ProviderAccountId = "acc_pending2",
                        ProductActivationStatus = "under_review",
                    },
                }
            );
        _accounts
            .Setup(a => a.AddAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()))
            .Callback<StudentPaymentAccount, CancellationToken>((row, _) => row.Id = 12)
            .Returns(Task.CompletedTask);
        _accounts.Setup(a => a.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.StartOnboardingAsync(StudentUserId, ValidRequest());

        Assert.Equal("PendingActivation", result.Data!.AccountStatus);
        Assert.False(result.Data.IsReadyForPayout);
    }

    [Fact]
    public async Task H_ProviderConfirmsActivation()
    {
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((StudentPaymentAccount?)null);
        _route
            .Setup(r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProviderLinkedAccountCreateResult
                {
                    Succeeded = true,
                    Account = new ProviderLinkedAccountDetails
                    {
                        ProviderAccountId = "acc_active2",
                        ProductActivationStatus = "activated",
                    },
                }
            );
        _accounts
            .Setup(a => a.AddAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()))
            .Callback<StudentPaymentAccount, CancellationToken>((row, _) => row.Id = 13)
            .Returns(Task.CompletedTask);
        _accounts.Setup(a => a.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.StartOnboardingAsync(StudentUserId, ValidRequest());

        Assert.Equal("Active", result.Data!.AccountStatus);
        Assert.True(result.Data.IsReadyForPayout);
    }

    [Fact]
    public async Task I_InvalidOnboardingInput_Rejected()
    {
        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.StartOnboardingAsync(
            StudentUserId,
            new StudentPayoutOnboardingRequest
            {
                LegalName = "Ada",
                Email = "bad",
                Phone = "1",
                SettlementMethod = "bank_account",
                TncAccepted = false,
                ConfirmSubmission = false,
            }
        );

        Assert.True(result.ValidationFailed);
        Assert.NotEmpty(result.Errors);
        _route.Verify(
            r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task J_ProviderTimeout_Ambiguous_NoLocalRow()
    {
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((StudentPaymentAccount?)null);
        _route
            .Setup(r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProviderLinkedAccountCreateResult
                {
                    Succeeded = false,
                    IsAmbiguousFailure = true,
                    ErrorCode = "provider_timeout",
                    ErrorMessage = "timed out",
                }
            );

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.StartOnboardingAsync(StudentUserId, ValidRequest());

        Assert.True(result.AmbiguousFailure);
        _accounts.Verify(
            a => a.AddAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task K_ProviderApiFailure_NoLocalRow()
    {
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((StudentPaymentAccount?)null);
        _route
            .Setup(r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProviderLinkedAccountCreateResult
                {
                    Succeeded = false,
                    ErrorCode = "BAD_REQUEST_ERROR",
                    ErrorMessage = "Invalid IFSC",
                }
            );

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.StartOnboardingAsync(StudentUserId, ValidRequest());

        Assert.False(result.Succeeded);
        Assert.Contains("Invalid IFSC", result.Error!);
        _accounts.Verify(
            a => a.AddAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task L_IdempotentRetry_ReplacesRejected()
    {
        var rejected = new StudentPaymentAccount
        {
            Id = 7,
            StudentUserId = StudentUserId,
            Provider = "Razorpay",
            ProviderAccountId = "acc_old",
            AccountStatus = StudentPaymentAccountStatus.Rejected,
            IsCurrent = true,
        };
        _accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentUserId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(rejected);
        _route
            .Setup(r =>
                r.CreateCompositeLinkedAccountAsync(
                    It.IsAny<ProviderLinkedAccountCreateRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ProviderLinkedAccountCreateResult
                {
                    Succeeded = true,
                    Account = new ProviderLinkedAccountDetails
                    {
                        ProviderAccountId = "acc_new",
                        ProductActivationStatus = "under_review",
                    },
                }
            );
        _accounts
            .Setup(a => a.UpdateAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _accounts
            .Setup(a => a.AddAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()))
            .Callback<StudentPaymentAccount, CancellationToken>((row, _) => row.Id = 20)
            .Returns(Task.CompletedTask);
        _accounts.Setup(a => a.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.RetryOnboardingAsync(StudentUserId, ValidRequest());

        Assert.True(result.Succeeded);
        Assert.False(rejected.IsCurrent);
        Assert.Equal(20, result.Data!.AccountId);
        Assert.Equal("PendingActivation", result.Data.AccountStatus);
        Assert.False(result.Data.IsReadyForPayout);
    }

    [Fact]
    public async Task B_WebhookUsesProviderAccountId_NotOtherStudent()
    {
        var account = new StudentPaymentAccount
        {
            Id = 3,
            StudentUserId = StudentUserId,
            Provider = "Razorpay",
            ProviderAccountId = "acc_mine",
            AccountStatus = StudentPaymentAccountStatus.PendingActivation,
            IsCurrent = true,
        };
        _accounts
            .Setup(a =>
                a.GetByProviderAccountIdForUpdateAsync(
                    "Razorpay",
                    "acc_mine",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(account);
        _accounts
            .Setup(a => a.UpdateAsync(It.IsAny<StudentPaymentAccount>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _accounts.Setup(a => a.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var sut = CreateSut(routeEnabled: true, routeConfigured: true);
        var result = await sut.ApplyProviderRouteAccountEventAsync(
            "acc_mine",
            "product.route.activated"
        );

        Assert.Equal(WebhookEventHandleOutcome.RouteAccountApplied, result.Outcome);
        Assert.Equal(StudentPaymentAccountStatus.Active, account.AccountStatus);
        Assert.Equal(StudentUserId, account.StudentUserId);
    }

    [Fact]
    public void MaskProviderAccountId_NeverReturnsRawId()
    {
        Assert.Equal("acc****3456", StudentPaymentAccountService.MaskProviderAccountId("acc_ABCDEF123456"));
        Assert.NotEqual(
            "acc_ABCDEF123456",
            StudentPaymentAccountService.MaskProviderAccountId("acc_ABCDEF123456")
        );
    }
}
