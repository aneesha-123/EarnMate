namespace EarnMate.Application.Models.DTO;

/// <summary>
/// Student-submitted Route composite onboarding payload.
/// ProviderAccountId is never accepted from the client.
/// </summary>
public sealed class StudentPayoutOnboardingRequest
{
    public string LegalName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;

    /// <summary>bank_account (recommended for Test Mode) or upi (live keys only per Razorpay docs).</summary>
    public string SettlementMethod { get; init; } = "bank_account";

    public string? BankAccountNumber { get; init; }
    public string? BankIfsc { get; init; }
    public string? BankBeneficiaryName { get; init; }
    public string? UpiVpa { get; init; }
    public string? UpiBeneficiaryName { get; init; }

    public bool TncAccepted { get; init; }
    public bool ConfirmSubmission { get; init; }
}

public sealed class StudentPayoutOnboardingResult
{
    public bool Succeeded { get; init; }
    public bool FeatureDisabled { get; init; }
    public bool Conflict { get; init; }
    public bool ValidationFailed { get; init; }
    public bool AmbiguousFailure { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
    public StudentPaymentAccountResponse? Data { get; init; }

    public static StudentPayoutOnboardingResult Ok(StudentPaymentAccountResponse data) =>
        new() { Succeeded = true, Data = data };

    public static StudentPayoutOnboardingResult Disabled(string error) =>
        new() { FeatureDisabled = true, Error = error };

    public static StudentPayoutOnboardingResult Conflicted(
        string error,
        StudentPaymentAccountResponse? data = null
    ) =>
        new()
        {
            Conflict = true,
            Error = error,
            Data = data,
        };

    public static StudentPayoutOnboardingResult Invalid(string error, params string[] errors) =>
        new()
        {
            ValidationFailed = true,
            Error = error,
            Errors = errors.Length == 0 ? new[] { error } : errors,
        };

    public static StudentPayoutOnboardingResult Fail(string error, bool ambiguous = false) =>
        new()
        {
            Error = error,
            AmbiguousFailure = ambiguous,
        };
}
