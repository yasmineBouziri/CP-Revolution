using CpHub.Infrastructure.Shared.Modules;
using CpHub.Modules.Search.Application;
using CpHub.Modules.Search.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.Search;

public sealed class SearchModule : IModule
{
    public string Name => "Search";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<SearchHandler>();
        services.AddScoped<ISearchPages>(sp => sp.GetRequiredService<SearchHandler>());
    }
}
