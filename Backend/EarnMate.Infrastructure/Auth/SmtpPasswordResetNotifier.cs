using EarnMate.Application.Auth;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace EarnMate.Infrastructure.Auth;

public class SmtpPasswordResetNotifier : IPasswordResetNotifier
{
    private readonly IConfiguration _config;
    private readonly ILogger<SmtpPasswordResetNotifier> _logger;

    public SmtpPasswordResetNotifier(
        IConfiguration config,
        ILogger<SmtpPasswordResetNotifier> logger
    )
    {
        _config = config;
        _logger = logger;
    }

    public async Task NotifyAsync(
        string contact,
        string code,
        CancellationToken cancellationToken = default
    )
    {
        var host = _config["Smtp:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            _logger.LogError("SMTP host is not configured. Password reset email was not sent.");
            return;
        }

        if (!int.TryParse(_config["Smtp:Port"], out var port))
        {
            port = 1025;
        }

        var useSsl = bool.TryParse(_config["Smtp:UseSsl"], out var parsedSsl) && parsedSsl;
        var fromAddress = _config["Smtp:FromAddress"];
        var fromName = _config["Smtp:FromName"];
        if (string.IsNullOrWhiteSpace(fromAddress))
        {
            _logger.LogError("SMTP from address is not configured. Password reset email was not sent.");
            return;
        }

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(fromName ?? "EarnMate", fromAddress));
            message.To.Add(MailboxAddress.Parse(contact));
            message.Subject = "Your EarnMate password reset code";
            message.Body = new TextPart("plain")
            {
                Text =
                    $"Your EarnMate password reset code is {code}. It expires in 5 minutes. If you did not request this, you can ignore this email.",
            };

            using var client = new SmtpClient();
            await client.ConnectAsync(host, port, SocketOptions(useSsl, port), cancellationToken);

            var username = _config["Smtp:Username"];
            var password = _config["Smtp:Password"];
            if (!string.IsNullOrWhiteSpace(username))
            {
                await client.AuthenticateAsync(username, password ?? string.Empty, cancellationToken);
            }

            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
            _logger.LogInformation("Password reset email was sent.");
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Password reset email could not be sent.");
        }
    }

    private static SecureSocketOptions SocketOptions(bool useSsl, int port)
    {
        if (!useSsl)
        {
            return SecureSocketOptions.None;
        }

        return port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
    }
}
