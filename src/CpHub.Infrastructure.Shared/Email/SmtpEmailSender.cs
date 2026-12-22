using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CpHub.Infrastructure.Shared.Email;

/// <summary>Real SMTP sender (works with Mailpit locally: Host=localhost, Port=1025, EnableSsl=false).</summary>
public sealed class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var o = options.Value;
        using var mail = new MailMessage
        {
            From = MailAddress.TryCreate(o.From, out var from) ? from : new MailAddress("no-reply@cphub.local", "CP Hub"),
            Subject = message.Subject,
            Body = message.HtmlBody,
            IsBodyHtml = true
        };
        mail.To.Add(message.To);
        if (message.TextBody is not null)
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.TextBody, null, "text/plain"));

        using var client = new SmtpClient(o.Host, o.Port) { EnableSsl = o.EnableSsl };
        if (!string.IsNullOrEmpty(o.User))
            client.Credentials = new NetworkCredential(o.User, o.Password);

        await client.SendMailAsync(mail, ct);
        logger.LogInformation("E-mail '{Subject}' sent", message.Subject);
    }
}

/// <summary>Development fallback when no SMTP host is configured: the message goes to the log.</summary>
public sealed class LogOnlyEmailSender(ILogger<LogOnlyEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        logger.LogInformation("[email not sent: no Smtp:Host] To={To} Subject={Subject}", message.To, message.Subject);
        return Task.CompletedTask;
    }
}
