using CpHub.Infrastructure.Shared.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.Admin;

public sealed class AdminModule : IModule
{
    public string Name => "Admin";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        // TODO: register this module's handlers, DbContext, contract implementations, widget providers.
    }
}
