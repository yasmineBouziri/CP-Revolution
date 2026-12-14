using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Infrastructure.Shared.Modules;

// Every module has exactly one class implementing this. The host calls Register at startup.
public interface IModule
{
    string Name { get; }
    void Register(IServiceCollection services, IConfiguration config);
}