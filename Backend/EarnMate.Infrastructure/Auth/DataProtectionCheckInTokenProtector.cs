using EarnMate.Application.Candidates;
using Microsoft.AspNetCore.DataProtection;

namespace EarnMate.Infrastructure.Auth;

public class DataProtectionCheckInTokenProtector : ICheckInTokenProtector
{
    private readonly IDataProtector _protector;

    public DataProtectionCheckInTokenProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("EarnMate.ShiftCheckInCode.v1");
    }

    public string Protect(string token) => _protector.Protect(token);

    public string Unprotect(string protectedToken) => _protector.Unprotect(protectedToken);
}
