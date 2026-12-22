using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Modules;
using CpHub.Modules.Community.Application;
using CpHub.Modules.Community.Infrastructure;
using CpHub.Modules.Community.Web;
using CpHub.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.Community;

public sealed class CommunityModule : IModule
{
    public string Name => "Community";

    public void Register(IServiceCollection services, IConfiguration config)
    {
        services.Configure<CommunityOptions>(config.GetSection(CommunityOptions.Section));
        var seed = config.GetValue<bool>($"{CommunityOptions.Section}:SeedDemo");

        services.AddSingleton(sp =>
        {
            var store = new InMemoryCommunityStore();
            if (seed)
                SeedData.Fill(store, sp.GetRequiredService<IClock>().UtcNow);
            return store;
        });
        services.AddSingleton<ICommunityStore>(sp => sp.GetRequiredService<InMemoryCommunityStore>());

        services.AddScoped<AuthorLookup>();
        services.AddScoped<FeedHandler>();
        services.AddScoped<PostPageHandler>();
        services.AddScoped<TrendingHandler>();
        services.AddScoped<KidsCornerHandler>();
        services.AddScoped<MentorQueueHandler>();
        services.AddScoped<CreatePostHandler>();
        services.AddScoped<PostActions>();
        services.AddScoped<KidQuestionActions>();
        services.AddScoped<ICommunityPages, CommunityPages>();

        services.AddScoped<IModerationSource, ReportsModerationSource>();
        services.AddScoped<ISearchSource, PostSearchSource>();
        services.AddScoped<ISearchSource, KidPostSearchSource>();
        services.AddScoped<IWidgetProvider, TrendingWidget>();
        services.AddScoped<IWidgetProvider, AskQuestionWidget>();
    }
}
