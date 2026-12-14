using CpHub.Contracts;
using Microsoft.Extensions.Configuration;

namespace CpHub.Infrastructure.Shared.Fakes;

// Dev-only stand-in until the Identity module provides the real ICurrentUser.
// Toggle "Dev:FakeUserIsKid" in appsettings.json to test the kids layout.
public sealed class FakeCurrentUser(IConfiguration config) : ICurrentUser
{
    private readonly bool _isKid = config.GetValue<bool>("Dev:FakeUserIsKid");

    public int? UserId => 1;
    public bool IsKid => _isKid;
    public LevelKey? Level => _isKid ? null : LevelKey.Beginner;
    public bool IsInRole(string role) => role == (_isKid ? Roles.Kid : Roles.Member);
}