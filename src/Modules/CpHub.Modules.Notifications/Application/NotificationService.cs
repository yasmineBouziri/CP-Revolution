using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Email;
using CpHub.Modules.Notifications.Domain;
using CpHub.SharedKernel;
using Microsoft.Extensions.Logging;

namespace CpHub.Modules.Notifications.Application;

/// <summary>
/// The one service every module uses to tell a user something (contract <see cref="INotificationService"/>).
/// Respects the user's per-type settings; kids get no e-mail except parent-related ones (spec 6.3).
/// </summary>
internal sealed class NotificationService(
    INotificationStore store,
    INotificationSettingsStore settingsStore,
    IRecipientAddressResolver addresses,
    IEmailSender email,
    IClock clock,
    IServiceProvider services,
    ILogger<NotificationService> logger) : INotificationService
{
    public async Task SendAsync(NotificationRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.UserId <= 0 || string.IsNullOrWhiteSpace(request.Title))
            return;

        var type = string.IsNullOrWhiteSpace(request.Type) ? NotificationTypes.General : request.Type.Trim().ToLowerInvariant();
        var settings = await settingsStore.GetAsync(request.UserId, ct);
        var pref = settings.For(type);

        if (pref.InApp)
        {
            await store.AddAsync(new Notification
            {
                Id = Guid.NewGuid().ToString("N"),
                UserId = request.UserId,
                Type = type,
                Title = request.Title.Trim(),
                Body = request.Body?.Trim() ?? string.Empty,
                Link = SafeLink(request.Link),
                CreatedAtUtc = clock.UtcNow
            }, ct);
        }

        if (pref.Email && await MayEmailAsync(request.UserId, type, ct))
            await SendEmailAsync(request, ct);
    }

    private async Task<bool> MayEmailAsync(int userId, string type, CancellationToken ct)
    {
        if (type == NotificationTypes.Parent)
            return true;
        // IUserDirectory is optional: when Identity is not loaded we cannot know, so we stay safe and allow
        // only when the user is known not to be a kid.
        if (services.GetService(typeof(IUserDirectory)) is not IUserDirectory directory)
            return false;
        var user = await directory.GetAsync(userId, ct);
        return user is not null && !string.Equals(user.Role, Roles.Kid, StringComparison.OrdinalIgnoreCase);
    }

    private async Task SendEmailAsync(NotificationRequest request, CancellationToken ct)
    {
        try
        {
            var to = await addresses.GetEmailAsync(request.UserId, ct);
            if (string.IsNullOrWhiteSpace(to))
            {
                logger.LogInformation("No e-mail address for user {UserId}; e-mail for '{Type}' skipped", request.UserId, request.Type);
                return;
            }

            var body = System.Net.WebUtility.HtmlEncode(request.Body ?? string.Empty);
            var link = SafeLink(request.Link);
            var html = $"<p>{body}</p>" + (link is null ? "" : $"<p><a href=\"{System.Net.WebUtility.HtmlEncode(link)}\">Open in CP Hub</a></p>");
            await email.SendAsync(new EmailMessage(to, request.Title, html, request.Body), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // An e-mail failure must never break the action that triggered it.
            logger.LogWarning(ex, "E-mail notification to user {UserId} failed", request.UserId);
        }
    }

    /// <summary>Only site-relative links ("/community/post/1") or http(s) URLs are kept.</summary>
    internal static string? SafeLink(string? link)
    {
        if (string.IsNullOrWhiteSpace(link))
            return null;
        link = link.Trim();
        if (link.StartsWith('/') && !link.StartsWith("//", StringComparison.Ordinal))
            return link;
        return Uri.TryCreate(link, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.ToString()
            : null;
    }
}
