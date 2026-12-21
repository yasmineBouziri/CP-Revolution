using CpHub.Contracts;
using CpHub.Modules.Judge;
using CpHub.Modules.KidsAdventure.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.KidsAdventure.Tests;

public sealed class JudgeIntegrationTests
{
    [Fact]
    public void Modules_Register_With_Valid_Scoped_Lifetimes_For_Db_Readiness()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();

        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        new JudgeModule().Register(services, config);
        new KidsAdventureModule().Register(services, config);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        using var scope = provider.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IJudgeService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IProblemCatalog>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IKidsRepository>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IKidsJudgeAdapter>());
    }

    [Fact]
    public async Task KidsJudgeAdapter_Uses_Live_IJudgeService_When_JudgeModule_Is_Registered()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Modules:Judge:UseFake"] = "true"
            })
            .Build();

        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        new JudgeModule().Register(services, config);
        new KidsAdventureModule().Register(services, config);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        using var scope = provider.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IAdventureCatalog>();
        var adapter = scope.ServiceProvider.GetRequiredService<IKidsJudgeAdapter>();

        var quest = catalog.GetAllQuests().First();
        var spellOutcome = await adapter.EvaluateSpellAsync(quest, quest.Spell.ExpectedValue);
        Assert.True(spellOutcome.UsedLiveJudge);

        var training = catalog.GetTrainingProblems().First();
        var trainingOutcome = await adapter.EvaluateTrainingAsync(
            userId: 1,
            training,
            "#include <iostream>\nint main(){ std::cout << \"Salam Medina!\"; return 0; }",
            isSubmit: false);
        Assert.True(trainingOutcome.UsedLiveJudge);
    }

    [Fact]
    public async Task KidsAdventure_Registers_ISearchSource_With_Real_Kid_Results()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();

        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        new KidsAdventureModule().Register(services, config);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        using var scope = provider.CreateScope();
        var searchSources = scope.ServiceProvider.GetServices<ISearchSource>().ToList();
        var kidsSource = Assert.Single(searchSources, s => s.Kind == "kids");

        var hits = await kidsSource.SearchAsync("lantern", 10);
        Assert.NotEmpty(hits);
        Assert.All(hits, h =>
        {
            Assert.Equal("kids", h.Kind);
            Assert.StartsWith("/kids", h.Url, StringComparison.Ordinal);
        });
    }
}
