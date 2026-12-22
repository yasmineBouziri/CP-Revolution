using CpHub.Contracts;
using CpHub.Infrastructure.Shared;
using CpHub.Infrastructure.Shared.Modules;
using CpHub.Modules.Calendar.Application;
using CpHub.Modules.Calendar.Infrastructure;
using CpHub.Modules.Calendar.Web;
using CpHub.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.Calendar;

public sealed class CalendarModule : IModule
{
    public string Name => "Calendar";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        services.Configure<CalendarOptions>(config.GetSection(CalendarOptions.Section));
        var seed = config.GetValue<bool>($"{CalendarOptions.Section}:SeedDemo");

        // Store: sources are always seeded (they are reference data); demo events only when SeedDemo is on.
        services.AddSingleton(sp =>
        {
            var store = new InMemoryCalendarStore();
            SeedData.Sources(store);
            if (seed)
                SeedData.EventsAsync(store, sp.GetRequiredService<IClock>()).GetAwaiter().GetResult();
            return store;
        });
        services.AddSingleton<ICalendarStore>(sp => sp.GetRequiredService<InMemoryCalendarStore>());

        services.AddScoped<GetCalendarPageHandler>();
        services.AddScoped<GetEventDetailsHandler>();
        services.AddScoped<NextContestQuery>();
        services.AddScoped<RegisterHandler>();
        services.AddScoped<UnregisterHandler>();
        services.AddScoped<ToggleFollowHandler>();
        services.AddScoped<CreateEventHandler>();
        services.AddScoped<ICalendarPages, CalendarPages>();

        services.AddScoped<ReminderDispatcher>();
        services.AddScoped<KeyedContestImporter>();
        services.AddBackgroundJob<ReminderJob>();
        services.AddBackgroundJob<ContestImportJob>();

        services.AddScoped<IModerationSource, DraftEventsModerationSource>();
        services.AddScoped<IWidgetProvider>(_ => new NextContestWidget(WidgetSlots.LearnSide, 30));
        services.AddScoped<IWidgetProvider>(_ => new NextContestWidget(WidgetSlots.CommunitySide, 30));
    }
}
