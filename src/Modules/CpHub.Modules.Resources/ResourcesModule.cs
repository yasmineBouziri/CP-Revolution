using CpHub.Infrastructure.Shared.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.Resources;

public sealed class ResourcesModule : IModule
{
    public string Name => "Resources";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        // TODO: register this module's handlers, DbContext, contract implementations, widget providers.
    }
}
