using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Modules;
using CpHub.Modules.KidsAdventure.Application;
using CpHub.Modules.KidsAdventure.Infrastructure;
using CpHub.Modules.KidsAdventure.Web;
using CpHub.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace CpHub.Modules.KidsAdventure;

public sealed class KidsAdventureModule : IModule
{
    public string Name => "KidsAdventure";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        services.TryAddSingleton<IClock, KidsSystemClock>();
        services.TryAddScoped<IEventBus, NoOpEventBus>();

        services.AddSingleton<IAdventureCatalog, JsonAdventureCatalog>();
        services.AddSingleton(sp =>
        {
            var env = sp.GetService<IHostEnvironment>();
            var root = env?.ContentRootPath ?? AppContext.BaseDirectory;
            return new FileKidsRepository(Path.Combine(root, "App_Data", "kids-adventure.json"));
        });
        services.AddScoped<IKidsRepository>(sp => sp.GetRequiredService<FileKidsRepository>());
        services.AddScoped<IKidsJudgeAdapter, KidsJudgeAdapter>();
        services.AddScoped<KidsAdventureService>();
        services.AddScoped<IKidsAdventurePages>(sp => sp.GetRequiredService<KidsAdventureService>());
        services.AddScoped<ISearchSource, KidsAdventureSearchSource>();
    }
}
