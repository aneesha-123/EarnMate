using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace EarnMate.Application.Validation;

public static class ContactRules
{
    private static readonly Regex NepalMobile = new(
        @"^(98|97)\d{8}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    public static bool IsValidEmailOrPhone(string? contact)
    {
        if (string.IsNullOrWhiteSpace(contact))
        {
            return false;
        }

        var value = contact.Trim();
        if (value.Contains('@'))
        {
            return new EmailAddressAttribute().IsValid(value);
        }

        return NepalMobile.IsMatch(value);
    }
}
