using CpHub.Infrastructure.Shared.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.Community;

public sealed class CommunityModule : IModule
{
    public string Name => "Community";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        // TODO: register this module's handlers, DbContext, contract implementations, widget providers.
    }
}
