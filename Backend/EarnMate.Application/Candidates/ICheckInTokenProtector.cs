namespace EarnMate.Application.Candidates;

public interface ICheckInTokenProtector
{
    string Protect(string token);
    string Unprotect(string protectedToken);
}
