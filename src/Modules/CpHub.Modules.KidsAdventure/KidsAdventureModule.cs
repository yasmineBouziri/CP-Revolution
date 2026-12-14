using CpHub.Infrastructure.Shared.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.KidsAdventure;

public sealed class KidsAdventureModule : IModule
{
    public string Name => "KidsAdventure";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        // TODO: register this module's handlers, DbContext, contract implementations, widget providers.
    }
}
