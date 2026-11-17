using System.Text.RegularExpressions;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Options;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EarnMate.Application.Payments;

public sealed class StudentPaymentAccountService : IStudentPaymentAccountService
{
    private static readonly Regex EmailRegex =
        new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex IfscRegex =
        new(@"^[A-Z]{4}0[A-Z0-9]{6}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex PhoneRegex =
        new(@"^\+?[0-9]{8,15}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BankAccountRegex =
        new(@"^[0-9]{5,20}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex VpaRegex =
        new(@"^[a-zA-Z0-9.\-_]{2,256}@[a-zA-Z]{2,64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly IStudentPaymentAccountRepository _accounts;
    private readonly IRazorpayRouteAccountClient _route;
    private readonly IPaymentProvider _provider;
    private readonly RazorpayRouteOptions _routeOptions;
    private readonly ILogger<StudentPaymentAccountService> _logger;

    public StudentPaymentAccountService(
        IStudentPaymentAccountRepository accounts,
        IRazorpayRouteAccountClient route,
        IPaymentProvider provider,
        IOptions<RazorpayRouteOptions> routeOptions,
        ILogger<StudentPaymentAccountService> logger
    )
    {
        _accounts = accounts;
        _route = route;
        _provider = provider;
        _routeOptions = routeOptions.Value;
        _logger = logger;
    }

    public async Task<StudentPaymentAccountResponse> GetMyAccountAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    )
    {
        var account = await _accounts.GetCurrentByStudentAndProviderAsync(
            studentUserId,
            _provider.ProviderName,
            cancellationToken
        );

        return MapResponse(account);
    }

    public Task<StudentPayoutOnboardingResult> StartOnboardingAsync(
        int studentUserId,
        StudentPayoutOnboardingRequest request,
        CancellationToken cancellationToken = default
    ) => OnboardAsync(studentUserId, request, allowReplaceRejected: false, cancellationToken);

    public Task<StudentPayoutOnboardingResult> RetryOnboardingAsync(
        int studentUserId,
        StudentPayoutOnboardingRequest request,
        CancellationToken cancellationToken = default
    ) => OnboardAsync(studentUserId, request, allowReplaceRejected: true, cancellationToken);

    public async Task<StudentPayoutOnboardingResult> SyncMyAccountStatusAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    )
    {
        if (!_routeOptions.Enabled || !_route.IsConfigured)
        {
            return StudentPayoutOnboardingResult.Disabled(
                "Razorpay Route status sync is disabled until RazorpayRoute is enabled with approved credentials."
            );
        }

        var account = await _accounts.GetCurrentByStudentAndProviderAsync(
            studentUserId,
            _provider.ProviderName,
            cancellationToken
        );
        if (account is null || string.IsNullOrWhiteSpace(account.ProviderAccountId))
        {
            return StudentPayoutOnboardingResult.Fail("No payout account is linked to sync.");
        }

        var details = await _route.FetchLinkedAccountAsync(
            account.ProviderAccountId,
            cancellationToken
        );
        if (details is null)
        {
            return StudentPayoutOnboardingResult.Fail(
                "Provider account status could not be retrieved."
            );
        }

        ApplyProviderDetails(account, details);
        await _accounts.UpdateAsync(account, cancellationToken);
        await _accounts.SaveChangesAsync(cancellationToken);

        return StudentPayoutOnboardingResult.Ok(MapResponse(account));
    }

    public async Task<WebhookEventHandleResult> ApplyProviderRouteAccountEventAsync(
        string? providerAccountId,
        string eventType,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(providerAccountId))
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.MissingIdentifiers,
                eventType,
                reason: "Route account event is missing linked account id."
            );
        }

        var account = await _accounts.GetByProviderAccountIdForUpdateAsync(
            _provider.ProviderName,
            providerAccountId.Trim(),
            cancellationToken
        );
        if (account is null)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.RouteAccountNotFound,
                eventType,
                reason: "No local StudentPaymentAccount matches provider linked account id."
            );
        }

        if (string.Equals(eventType, "account.updated", StringComparison.Ordinal))
        {
            account.LastSyncedAt = DateTime.UtcNow;
            account.UpdatedAt = DateTime.UtcNow;
            await _accounts.UpdateAsync(account, cancellationToken);
            await _accounts.SaveChangesAsync(cancellationToken);
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.IgnoredNonFunding,
                eventType,
                reason: "account.updated acknowledged without inventing an activation transition."
            );
        }

        var next = StudentPaymentAccountStatusMapper.FromRouteWebhookEvent(eventType);
        if (
            account.AccountStatus == StudentPaymentAccountStatus.Active
            && next != StudentPaymentAccountStatus.Active
            && next != StudentPaymentAccountStatus.Suspended
        )
        {
            _logger.LogInformation(
                "Ignoring out-of-order Route webhook {Event} for account {AccountId}; local status is Active.",
                eventType,
                account.Id
            );
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.IgnoredNonFunding,
                eventType,
                reason: "Active account not downgraded by non-terminal Route webhook."
            );
        }

        account.AccountStatus = next;
        account.ProviderActivationStatus =
            StudentPaymentAccountStatusMapper.ActivationFromRouteWebhookEvent(eventType)
            ?? account.ProviderActivationStatus;
        account.LastSyncedAt = DateTime.UtcNow;
        account.UpdatedAt = DateTime.UtcNow;
        if (next == StudentPaymentAccountStatus.Active)
        {
            account.ActivatedAt ??= DateTime.UtcNow;
            account.FailureReason = null;
        }
        else if (next == StudentPaymentAccountStatus.Rejected)
        {
            account.FailureReason =
                "Provider requires clarification on the linked account (see Razorpay Dashboard).";
        }

        await _accounts.UpdateAsync(account, cancellationToken);
        await _accounts.SaveChangesAsync(cancellationToken);

        return WebhookEventHandleResult.Create(
            WebhookEventHandleOutcome.RouteAccountApplied,
            eventType
        );
    }

    private async Task<StudentPayoutOnboardingResult> OnboardAsync(
        int studentUserId,
        StudentPayoutOnboardingRequest request,
        bool allowReplaceRejected,
        CancellationToken cancellationToken
    )
    {
        if (!_routeOptions.Enabled || !_route.IsConfigured)
        {
            _logger.LogInformation(
                "Student {StudentUserId} requested payout onboarding; RazorpayRoute is disabled.",
                studentUserId
            );
            return StudentPayoutOnboardingResult.Disabled(
                "Payout account linking is not available yet. Razorpay Route onboarding requires RazorpayRoute:Enabled with approved merchant credentials."
            );
        }

        var validation = ValidateRequest(request);
        if (validation is not null)
        {
            return validation;
        }

        var existing = await _accounts.GetCurrentByStudentAndProviderAsync(
            studentUserId,
            _provider.ProviderName,
            cancellationToken
        );

        if (existing is not null)
        {
            if (existing.AccountStatus == StudentPaymentAccountStatus.Active)
            {
                return StudentPayoutOnboardingResult.Conflicted(
                    "An active payout account is already linked.",
                    MapResponse(existing)
                );
            }

            if (
                existing.AccountStatus
                    is StudentPaymentAccountStatus.Created
                        or StudentPaymentAccountStatus.PendingActivation
            )
            {
                return StudentPayoutOnboardingResult.Conflicted(
                    "Payout account onboarding is already in progress. Use status sync instead of creating another account.",
                    MapResponse(existing)
                );
            }

            if (
                !allowReplaceRejected
                && existing.AccountStatus
                    is StudentPaymentAccountStatus.Rejected
                        or StudentPaymentAccountStatus.Suspended
                        or StudentPaymentAccountStatus.Inactive
            )
            {
                return StudentPayoutOnboardingResult.Conflicted(
                    "Existing payout account was not accepted. Use retry onboarding to submit again.",
                    MapResponse(existing)
                );
            }

            if (allowReplaceRejected)
            {
                existing.IsCurrent = false;
                existing.DeactivatedAt = DateTime.UtcNow;
                existing.UpdatedAt = DateTime.UtcNow;
                await _accounts.UpdateAsync(existing, cancellationToken);
            }
        }

        var referenceId = BuildReferenceId(studentUserId);
        var idempotencyKey = Guid.NewGuid().ToString("D");
        var providerRequest = new ProviderLinkedAccountCreateRequest
        {
            ReferenceId = referenceId,
            LegalBusinessName = request.LegalName.Trim(),
            Email = request.Email.Trim(),
            Phone = NormalizePhone(request.Phone),
            IdempotencyKey = idempotencyKey,
            SettlementMethod = request.SettlementMethod.Trim().ToLowerInvariant(),
            BankAccountNumber = request.BankAccountNumber?.Trim(),
            BankIfsc = request.BankIfsc?.Trim().ToUpperInvariant(),
            BankBeneficiaryName = string.IsNullOrWhiteSpace(request.BankBeneficiaryName)
                ? request.LegalName.Trim()
                : request.BankBeneficiaryName.Trim(),
            UpiVpa = request.UpiVpa?.Trim(),
            UpiBeneficiaryName = string.IsNullOrWhiteSpace(request.UpiBeneficiaryName)
                ? request.LegalName.Trim()
                : request.UpiBeneficiaryName.Trim(),
            Notes = new Dictionary<string, string>
            {
                ["earnmate_student_user_id"] = studentUserId.ToString(),
            },
        };

        var providerResult = await _route.CreateCompositeLinkedAccountAsync(
            providerRequest,
            cancellationToken
        );

        if (providerResult.IsAmbiguousFailure)
        {
            return StudentPayoutOnboardingResult.Fail(
                providerResult.ErrorMessage
                    ?? "Provider response was ambiguous. No local account was created.",
                ambiguous: true
            );
        }

        if (!providerResult.Succeeded || providerResult.Account is null)
        {
            return StudentPayoutOnboardingResult.Fail(
                providerResult.ErrorMessage
                    ?? "Provider rejected the payout account onboarding request."
            );
        }

        var details = providerResult.Account;
        var now = DateTime.UtcNow;
        var status = StudentPaymentAccountStatusMapper.FromProviderActivation(
            details.ProductActivationStatus,
            details.AccountStatus
        );

        var row = new StudentPaymentAccount
        {
            StudentUserId = studentUserId,
            Provider = _provider.ProviderName,
            ProviderAccountId = details.ProviderAccountId,
            OnboardingReferenceId = details.ReferenceId ?? referenceId,
            ProviderProductId = details.ProviderProductId,
            ProviderActivationStatus = details.ProductActivationStatus,
            AccountStatus = status,
            IsCurrent = true,
            ActivatedAt = status == StudentPaymentAccountStatus.Active ? now : null,
            FailureReason =
                status == StudentPaymentAccountStatus.Rejected
                    ? "Provider activation needs clarification."
                    : null,
            LastSyncedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _accounts.AddAsync(row, cancellationToken);
        await _accounts.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Persisted StudentPaymentAccount {AccountId} for student {StudentUserId} with provider {ProviderAccountId} status {Status}.",
            row.Id,
            studentUserId,
            row.ProviderAccountId,
            row.AccountStatus
        );

        return StudentPayoutOnboardingResult.Ok(MapResponse(row));
    }

    private StudentPaymentAccountResponse MapResponse(StudentPaymentAccount? account)
    {
        var onboardingEnabled = _routeOptions.Enabled && _route.IsConfigured;

        if (account is null)
        {
            return new StudentPaymentAccountResponse
            {
                Provider = _provider.ProviderName,
                IsReadyForPayout = false,
                OnboardingEnabled = onboardingEnabled,
                Message = onboardingEnabled
                    ? "No linked payout account. You can start Razorpay Route onboarding."
                    : "No linked payout account. Provider account onboarding is disabled until approved.",
            };
        }

        var ready =
            account.IsCurrent
            && account.AccountStatus == StudentPaymentAccountStatus.Active
            && !string.IsNullOrWhiteSpace(account.ProviderAccountId);

        return new StudentPaymentAccountResponse
        {
            AccountId = account.Id,
            Provider = account.Provider,
            AccountStatus = account.AccountStatus.ToString(),
            IsCurrent = account.IsCurrent,
            IsReadyForPayout = ready,
            OnboardingEnabled = onboardingEnabled,
            ActivatedAt = account.ActivatedAt,
            UpdatedAt = account.UpdatedAt,
            MaskedProviderAccountId = MaskProviderAccountId(account.ProviderAccountId),
            ProviderActivationStatus = account.ProviderActivationStatus,
            FailureReason = account.FailureReason,
            LastSyncedAt = account.LastSyncedAt,
            Message = ready
                ? "Payout account is active."
                : $"Payout account status is {account.AccountStatus}; transfers require an Active current account.",
        };
    }

    private static void ApplyProviderDetails(
        StudentPaymentAccount account,
        ProviderLinkedAccountDetails details
    )
    {
        var next = StudentPaymentAccountStatusMapper.FromProviderActivation(
            details.ProductActivationStatus,
            details.AccountStatus
        );

        if (
            account.AccountStatus == StudentPaymentAccountStatus.Active
            && next is StudentPaymentAccountStatus.PendingActivation or StudentPaymentAccountStatus.Created
        )
        {
            // Do not downgrade Active on stale fetch.
            account.LastSyncedAt = DateTime.UtcNow;
            account.UpdatedAt = DateTime.UtcNow;
            return;
        }

        account.ProviderProductId = details.ProviderProductId ?? account.ProviderProductId;
        account.ProviderActivationStatus =
            details.ProductActivationStatus ?? account.ProviderActivationStatus;
        account.AccountStatus = next;
        account.LastSyncedAt = DateTime.UtcNow;
        account.UpdatedAt = DateTime.UtcNow;
        if (next == StudentPaymentAccountStatus.Active)
        {
            account.ActivatedAt ??= DateTime.UtcNow;
            account.FailureReason = null;
        }
        else if (next == StudentPaymentAccountStatus.Rejected)
        {
            account.FailureReason ??= "Provider activation needs clarification.";
        }
    }

    private static StudentPayoutOnboardingResult? ValidateRequest(
        StudentPayoutOnboardingRequest request
    )
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(request.LegalName) || request.LegalName.Trim().Length < 4)
        {
            errors.Add("Legal name must be at least 4 characters.");
        }

        if (
            string.IsNullOrWhiteSpace(request.Email)
            || !EmailRegex.IsMatch(request.Email.Trim())
        )
        {
            errors.Add("A valid email is required.");
        }

        if (
            string.IsNullOrWhiteSpace(request.Phone)
            || !PhoneRegex.IsMatch(NormalizePhone(request.Phone))
        )
        {
            errors.Add("A valid mobile number is required.");
        }

        if (!request.TncAccepted)
        {
            errors.Add("You must accept the payout terms to continue.");
        }

        if (!request.ConfirmSubmission)
        {
            errors.Add("Please confirm the details before submitting.");
        }

        var method = (request.SettlementMethod ?? string.Empty).Trim().ToLowerInvariant();
        if (method is not ("bank_account" or "upi"))
        {
            errors.Add("Settlement method must be bank_account or upi.");
        }
        else if (method == "bank_account")
        {
            if (
                string.IsNullOrWhiteSpace(request.BankAccountNumber)
                || !BankAccountRegex.IsMatch(request.BankAccountNumber.Trim())
            )
            {
                errors.Add("A valid bank account number is required.");
            }

            if (
                string.IsNullOrWhiteSpace(request.BankIfsc)
                || !IfscRegex.IsMatch(request.BankIfsc.Trim().ToUpperInvariant())
            )
            {
                errors.Add("A valid IFSC code is required.");
            }
        }
        else
        {
            if (
                string.IsNullOrWhiteSpace(request.UpiVpa)
                || !VpaRegex.IsMatch(request.UpiVpa.Trim())
            )
            {
                errors.Add("A valid UPI VPA is required.");
            }
        }

        if (errors.Count > 0)
        {
            return StudentPayoutOnboardingResult.Invalid(
                "Onboarding details are invalid.",
                errors.ToArray()
            );
        }

        return null;
    }

    private static string BuildReferenceId(int studentUserId) =>
        $"earnmate_student_{studentUserId}_{DateTime.UtcNow:yyyyMMddHHmmssfff}";

    private static string NormalizePhone(string phone)
    {
        var trimmed = phone.Trim().Replace(" ", string.Empty);
        return trimmed;
    }

    /// <summary>Display-safe mask. Never returns the raw provider account id.</summary>
    public static string? MaskProviderAccountId(string? providerAccountId)
    {
        if (string.IsNullOrWhiteSpace(providerAccountId))
        {
            return null;
        }

        var value = providerAccountId.Trim();
        if (value.Length <= 4)
        {
            return "****";
        }

        if (value.Length <= 8)
        {
            return $"{value[..2]}****{value[^2..]}";
        }

        return $"{value[..3]}****{value[^4..]}";
    }
}
