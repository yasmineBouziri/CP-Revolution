using CpHub.Contracts;
using CpHub.Infrastructure.Shared;
using CpHub.Infrastructure.Shared.Modules;
using CpHub.Modules.Progress.Application;
using CpHub.Modules.Progress.Domain;
using CpHub.Modules.Progress.Infrastructure;
using CpHub.Modules.Progress.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.Progress;

public sealed class ProgressModule : IModule
{
    public string Name => "Progress";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        services.Configure<ProgressOptions>(config.GetSection(ProgressOptions.Section));

        services.AddSingleton<IProgressStore, InMemoryProgressStore>();

        // Badge rules (strategy): add a class here to add a badge
        services.AddSingleton<IBadgeRule, FirstSolveBadge>();
        services.AddSingleton<IBadgeRule, SevenDayStreakBadge>();
        services.AddSingleton<IBadgeRule, HundredProblemsBadge>();
        services.AddSingleton<IBadgeRule, FirstContestBadge>();
        services.AddSingleton<IBadgeRule, HelperBadge>();

        services.AddScoped<ActivityRecorder>();
        services.AddScoped<IActivityRecorder>(sp => sp.GetRequiredService<ActivityRecorder>());
        services.AddScoped<CodeforcesSync>();
        services.AddScoped<LinkHandleHandler>();
        services.AddScoped<VerifyHandleHandler>();
        services.AddScoped<UnlinkHandleHandler>();
        services.AddScoped<ProgressQueries>();
        services.AddScoped<IProgressPages, ProgressPages>();

        services.AddBackgroundJob<CodeforcesSyncJob>();
        services.AddHostedService<SeedData>();

        services.AddEventHandler<ProblemSolved, ProgressEventHandlers>();
        services.AddEventHandler<LessonCompleted, ProgressEventHandlers>();
        services.AddEventHandler<QuestCompleted, ProgressEventHandlers>();
        services.AddEventHandler<AnswerAccepted, ProgressEventHandlers>();
        services.AddEventHandler<RegistrationCreated, ProgressEventHandlers>();

        services.AddScoped<IWidgetProvider, LinkedAccountsWidget>();
        services.AddScoped<IWidgetProvider, BadgesWidget>();
        services.AddScoped<IWidgetProvider, TilesWidget>();
        services.AddScoped<IWidgetProvider, HeatmapWidget>();
        services.AddScoped<IWidgetProvider, WeeklyRankingWidget>();
    }
}
