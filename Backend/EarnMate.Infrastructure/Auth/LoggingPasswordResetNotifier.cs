using EarnMate.Application.Auth;
using Microsoft.Extensions.Logging;

namespace EarnMate.Infrastructure.Auth;

public class LoggingPasswordResetNotifier : IPasswordResetNotifier
{
    private readonly ILogger<LoggingPasswordResetNotifier> _logger;

    public LoggingPasswordResetNotifier(ILogger<LoggingPasswordResetNotifier> logger)
    {
        _logger = logger;
    }

    public Task NotifyAsync(
        string contact,
        string code,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogInformation(
            "Password reset code for {Contact}: {Code}. Use this only in local development.",
            contact,
            code
        );
        return Task.CompletedTask;
    }
}
