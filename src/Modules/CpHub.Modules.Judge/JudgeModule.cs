using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Modules;
using CpHub.Modules.Judge.Application;
using CpHub.Modules.Judge.Application.UseCases;
using CpHub.Modules.Judge.Infrastructure;
using CpHub.Modules.Judge.Web;
using CpHub.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CpHub.Modules.Judge;

public sealed class JudgeModule : IModule
{
    public string Name => "Judge";

    // The only place where this module plugs itself into the app (see spec 3.3, "registration class").
    public void Register(IServiceCollection services, IConfiguration config)
    {
        services.TryAddSingleton<IClock, SystemClock>();
        services.TryAddScoped<IEventBus, NoOpEventBus>();

        var (problems, testSets) = SeedData.Create();
        services.AddSingleton(_ => new InMemoryJudgeRepository(problems));
        services.AddScoped<IJudgeRepository>(sp => sp.GetRequiredService<InMemoryJudgeRepository>());
        services.AddSingleton(_ => new InMemoryJudgeDocumentStore(testSets));
        services.AddScoped<IJudgeDocumentStore>(sp => sp.GetRequiredService<InMemoryJudgeDocumentStore>());

        services.AddSingleton<ConfigurableJudgeRunner>();
        services.AddSingleton<IJudgeRunner>(sp => sp.GetRequiredService<ConfigurableJudgeRunner>());
        services.AddSingleton<IJudgeRunnerStatus>(sp => sp.GetRequiredService<ConfigurableJudgeRunner>());
        services.AddSingleton<IOutputChecker, TokenOutputChecker>();
        services.AddSingleton<IForbiddenApiScanner, ForbiddenApiScanner>();

        services.AddSingleton<ChannelSubmissionQueue>();
        services.AddSingleton<ISubmissionQueue>(sp => sp.GetRequiredService<ChannelSubmissionQueue>());
        services.AddHostedService<JudgeWorker>();

        services.AddScoped<SubmissionEvaluationPipeline>();
        services.AddScoped<RunCodeHandler>();
        services.AddScoped<SubmitCodeHandler>();
        services.AddScoped<GetPracticeListHandler>();
        services.AddScoped<GetProblemPageHandler>();
        services.AddScoped<GetSubmissionsHandler>();

        services.AddScoped<IJudgePages, JudgePages>();

        services.AddScoped<IProblemCatalog, ProblemCatalogService>();
        services.AddScoped<IJudgeService, JudgeService>();
        services.AddScoped<ISearchSource, JudgeSearchSource>();
    }
}
