using CpHub.Contracts;
using CpHub.Modules.Community.Web.ViewModels;

namespace CpHub.Modules.Community.Application;

/// <summary>
/// Author lines (name, initials, level colour). Reads <see cref="IUserDirectory"/> when Identity is loaded,
/// otherwise falls back to the demo names, so the module still demos on its own (spec 10.3).
/// </summary>
internal sealed class AuthorLookup(IServiceProvider services)
{
    internal static readonly Dictionary<int, UserSummary> DemoUsers = new()
    {
        [1] = new(1, "Sarra Ayari", "SA", LevelKey.Intermediate, 2, Roles.Member),
        [2] = new(2, "Youssef Ben Ali", "YB", LevelKey.Beginner, 3, Roles.Member),
        [3] = new(3, "Ines Trabelsi", "IT", LevelKey.Advanced, 1, Roles.Member),
        [7] = new(7, "Mentor Karim", "MK", LevelKey.Expert, 2, Roles.Mentor),
        [8] = new(8, "Mentor Amira", "MA", LevelKey.Expert, 1, Roles.Mentor),
        [9] = new(9, "INSAT CP Club", "IC", LevelKey.Advanced, 1, Roles.Organizer),
        [20] = new(20, "Little Coder", "LC", null, 1, Roles.Kid)
    };

    public async Task<Dictionary<int, UserSummary>> GetAsync(IEnumerable<int> ids, CancellationToken ct)
    {
        var wanted = ids.Distinct().ToList();
        var found = new Dictionary<int, UserSummary>();
        if (services.GetService(typeof(IUserDirectory)) is IUserDirectory directory && wanted.Count > 0)
            foreach (var u in await directory.GetManyAsync(wanted, ct))
                found[u.Id] = u;
        foreach (var id in wanted.Where(id => !found.ContainsKey(id)))
            found[id] = DemoUsers.GetValueOrDefault(id) ?? new UserSummary(id, $"Member {id}", "CP", LevelKey.Beginner, 1, Roles.Member);
        return found;
    }

    public static AuthorVm ToVm(UserSummary u, bool isMentor)
        => new(u.Id, u.DisplayName, u.Initials, u.Level, Math.Max(1, u.Stage), isMentor || string.Equals(u.Role, Roles.Mentor, StringComparison.OrdinalIgnoreCase));
}
