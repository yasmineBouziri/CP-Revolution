using CpHub.Infrastructure.Shared.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.Curriculum;

public sealed class CurriculumModule : IModule
{
    public string Name => "Curriculum";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        // TODO: register this module's handlers, DbContext, contract implementations, widget providers.
    }
}
