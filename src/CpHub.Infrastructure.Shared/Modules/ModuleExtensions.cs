using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Infrastructure.Shared.Modules;

public static class ModuleExtensions
{
    public static IMvcBuilder AddCpHubModules(
        this IMvcBuilder mvc, IConfiguration config, IEnumerable<IModule> modules)
    {
        foreach (var module in modules)
        {
            if (!config.GetValue($"Modules:{module.Name}:Enabled", true))
            {
                Console.WriteLine($"[modules] {module.Name}: disabled");
                continue;
            }

            module.Register(mvc.Services, config);
            mvc.AddApplicationPart(module.GetType().Assembly); // controllers of that module
            Console.WriteLine($"[modules] {module.Name}: loaded");
        }
        return mvc;
    }
}