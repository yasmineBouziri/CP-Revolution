using CpHub.Contracts;
using CpHub.Infrastructure.Shared;
using CpHub.Infrastructure.Shared.Modules;
using CpHub.Modules.Notifications.Application;
using CpHub.Modules.Notifications.Infrastructure;
using CpHub.Modules.Notifications.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.Notifications;

public sealed class NotificationsModule : IModule
{
    public string Name => "Notifications";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        services.Configure<NotificationsOptions>(config.GetSection(NotificationsOptions.Section));

        // Stores (in memory now; MongoDB "notifications" + "notification_settings" later, same ports)
        services.AddSingleton<INotificationStore, InMemoryNotificationStore>();
        services.AddSingleton<INotificationSettingsStore, InMemoryNotificationSettingsStore>();
        services.AddSingleton<IRecipientAddressResolver, ConfiguredRecipientAddressResolver>();

        // Contract
        services.AddScoped<INotificationService, NotificationService>();

        // Use cases and the controller's facade
        services.AddScoped<GetInboxHandler>();
        services.AddScoped<MarkReadHandler>();
        services.AddScoped<GetSettingsHandler>();
        services.AddScoped<SaveSettingsHandler>();
        services.AddScoped<NotificationHandlers>();
        services.AddScoped<INotificationPages, NotificationPages>();

        services.AddHostedService<SeedData>();

        // Event subscribers
        services.AddEventHandler<UserRegistered, NotificationEventHandlers>();
        services.AddEventHandler<AnswerPosted, NotificationEventHandlers>();
        services.AddEventHandler<AnswerAccepted, NotificationEventHandlers>();
        services.AddEventHandler<ResourceApproved, NotificationEventHandlers>();
        services.AddEventHandler<ResourceRejected, NotificationEventHandlers>();
        services.AddEventHandler<QuestCompleted, NotificationEventHandlers>();
    }
}
