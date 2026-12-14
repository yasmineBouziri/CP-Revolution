using CpHub.Infrastructure.Shared.Modules;
using CpHub.Modules.Admin;
using CpHub.Modules.Calendar;
using CpHub.Modules.Community;
using CpHub.Modules.Curriculum;
using CpHub.Modules.Identity;
using CpHub.Modules.Judge;
using CpHub.Modules.KidsAdventure;
using CpHub.Modules.Notebook;
using CpHub.Modules.Notifications;
using CpHub.Modules.Placement;
using CpHub.Modules.Progress;
using CpHub.Modules.Resources;
using CpHub.Modules.Search;

namespace CpHub.Web;

public static class ModuleList
{
    public static IEnumerable<IModule> All() =>
    [
        new IdentityModule(), new PlacementModule(), new CurriculumModule(),
        new NotebookModule(), new ResourcesModule(),
        new JudgeModule(), new KidsAdventureModule(), new SearchModule(), new AdminModule(),
        new CommunityModule(), new CalendarModule(), new ProgressModule(), new NotificationsModule()
    ];
}