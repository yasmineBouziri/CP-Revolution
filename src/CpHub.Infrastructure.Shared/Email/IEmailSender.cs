namespace CpHub.Infrastructure.Shared.Email;

public sealed record EmailMessage(string To, string Subject, string HtmlBody, string? TextBody = null);

/// <summary>Sends e-mail (spec 3.7). Real SMTP when configured, otherwise the message is only logged.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

/// <summary>SMTP settings. Host empty means "log only". Credentials live in user secrets, never in git.</summary>
public sealed class SmtpOptions
{
    public const string Section = "Smtp";

    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string? User { get; set; }
    public string? Password { get; set; }
    public string From { get; set; } = "CP Hub <no-reply@cphub.local>";
}
