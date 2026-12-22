using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Codeforces;
using CpHub.Infrastructure.Shared.Email;
using CpHub.Infrastructure.Shared.Events;
using CpHub.Infrastructure.Shared.Files;
using CpHub.Infrastructure.Shared.Jobs;
using CpHub.Infrastructure.Shared.Time;
using CpHub.SharedKernel;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CpHub.Infrastructure.Shared;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Shared plumbing every module can rely on (spec 3.7 and 10.1, track C foundation duty).
    /// Called by the host BEFORE the modules register, so modules' TryAdd fallbacks never win.
    /// </summary>
    public static IServiceCollection AddCpHubSharedInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.TryAddSingleton<IClock, SystemClock>();
        services.TryAddScoped<IEventBus, InProcessEventBus>();

        services.Configure<FileStorageOptions>(config.GetSection(FileStorageOptions.Section));
        services.TryAddSingleton<IFileStorage, LocalFileStorage>();

        services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.Section));
        services.TryAddSingleton<IEmailSender>(sp =>
            string.IsNullOrWhiteSpace(sp.GetRequiredService<IOptions<SmtpOptions>>().Value.Host)
                ? ActivatorUtilities.CreateInstance<LogOnlyEmailSender>(sp)
                : ActivatorUtilities.CreateInstance<SmtpEmailSender>(sp));

        services.AddHostedService<BackgroundJobHost>();

        services.AddMemoryCache();
        services.Configure<CodeforcesOptions>(config.GetSection(CodeforcesOptions.Section));
        services.AddHttpClient<HttpCodeforcesClient>((sp, http) =>
        {
            http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<CodeforcesOptions>>().Value.BaseUrl);
            http.Timeout = TimeSpan.FromSeconds(20);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("CpHub/1.0");
        });
        services.TryAddScoped<ICodeforcesClient>(sp =>
        {
            if (sp.GetRequiredService<IOptions<CodeforcesOptions>>().Value.UseFake)
                return new FakeCodeforcesClient();
            ICodeforcesClient client = sp.GetRequiredService<HttpCodeforcesClient>();
            client = new RateLimitedCodeforcesClient(client, sp.GetRequiredService<IOptions<CodeforcesOptions>>());
            return new CachingCodeforcesClient(client, sp.GetRequiredService<IMemoryCache>());
        });
        services.TryAddKeyedScoped<IContestSource, CodeforcesContestSource>(CodeforcesContestSource.Key);
        services.TryAddKeyedScoped<ISubmissionSource, CodeforcesSubmissionSource>(CodeforcesSubmissionSource.Key);

        return services;
    }

    /// <summary>Registers an event subscriber. A module calls this in its Register method.</summary>
    public static IServiceCollection AddEventHandler<TEvent, THandler>(this IServiceCollection services)
        where TEvent : IDomainEvent
        where THandler : class, IEventHandler<TEvent>
    {
        services.AddScoped<IEventHandler<TEvent>, THandler>();
        return services;
    }

    /// <summary>Registers a recurring job run by <see cref="BackgroundJobHost"/>.</summary>
    public static IServiceCollection AddBackgroundJob<TJob>(this IServiceCollection services)
        where TJob : class, IBackgroundJob
    {
        services.AddSingleton<IBackgroundJob, TJob>();
        return services;
    }
}
