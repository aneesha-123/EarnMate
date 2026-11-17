using Microsoft.Extensions.Options;

namespace EarnMate.Application.Options;

public sealed class TransfersOptions
{
    public const string SectionName = "Transfers";

    /// <summary>
    /// When false (default), transfer creation and provider transfer HTTP must not run.
    /// Eligibility and history reads may still operate.
    /// </summary>
    public bool Enabled { get; set; }
}

public sealed class TransfersOptionsValidator : IValidateOptions<TransfersOptions>
{
    public ValidateOptionsResult Validate(string? name, TransfersOptions options)
    {
        // Enabled may only be true via explicit local/User Secrets override — never invent defaults.
        return ValidateOptionsResult.Success;
    }
}
