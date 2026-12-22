using CpHub.Contracts;

namespace CpHub.Modules.Notifications.Application;

/// <summary>Subscribers (spec 3.4): each one asks the factory what to send and hands it to the service.</summary>
internal sealed class NotificationEventHandlers(INotificationService notifications) :
    IEventHandler<UserRegistered>,
    IEventHandler<AnswerPosted>,
    IEventHandler<AnswerAccepted>,
    IEventHandler<ResourceApproved>,
    IEventHandler<ResourceRejected>,
    IEventHandler<QuestCompleted>
{
    public Task HandleAsync(UserRegistered e, CancellationToken ct = default) => SendAllAsync(NotificationFactory.From(e), ct);
    public Task HandleAsync(AnswerPosted e, CancellationToken ct = default) => SendAllAsync(NotificationFactory.From(e), ct);
    public Task HandleAsync(AnswerAccepted e, CancellationToken ct = default) => SendAllAsync(NotificationFactory.From(e), ct);
    public Task HandleAsync(ResourceApproved e, CancellationToken ct = default) => SendAllAsync(NotificationFactory.From(e), ct);
    public Task HandleAsync(ResourceRejected e, CancellationToken ct = default) => SendAllAsync(NotificationFactory.From(e), ct);
    public Task HandleAsync(QuestCompleted e, CancellationToken ct = default) => SendAllAsync(NotificationFactory.From(e), ct);

    private async Task SendAllAsync(IEnumerable<NotificationRequest> requests, CancellationToken ct)
    {
        foreach (var request in requests)
            await notifications.SendAsync(request, ct);
    }
}
