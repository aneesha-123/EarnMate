namespace EarnMate.Application.Auth;

public interface IPasswordResetNotifier
{
    Task NotifyAsync(string contact, string code, CancellationToken cancellationToken = default);
}
