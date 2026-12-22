using CpHub.Contracts;
using Microsoft.Extensions.Configuration;

namespace CpHub.Infrastructure.Shared.Fakes;

// Dev-only stand-in until the Identity module provides the real ICurrentUser.
// appsettings: "Dev:FakeUserIsKid" (kids layout), "Dev:FakeUserRole" (Member, Mentor, Organizer, Admin),
// "Dev:FakeUserId" (act as another user, e.g. to test "no voting on your own post").
public sealed class FakeCurrentUser(IConfiguration config) : ICurrentUser
{
    private readonly bool _isKid = config.GetValue<bool>("Dev:FakeUserIsKid");
    private readonly string _role = config["Dev:FakeUserRole"] is { Length: > 0 } r ? r : Roles.Member;

    public int? UserId => config.GetValue<int?>("Dev:FakeUserId") ?? 1;
    public bool IsKid => _isKid;
    public LevelKey? Level => _isKid ? null : LevelKey.Beginner;
    public bool IsInRole(string role) => string.Equals(role, _isKid ? Roles.Kid : _role, StringComparison.OrdinalIgnoreCase);
}
