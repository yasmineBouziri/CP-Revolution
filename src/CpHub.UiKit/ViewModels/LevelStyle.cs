using CpHub.Contracts;

namespace CpHub.UiKit.ViewModels;

/// <summary>
/// Maps a <see cref="LevelKey"/> to its theme CSS modifier class.
/// </summary>
public static class LevelStyle
{
    /// <summary>
    /// Returns the CSS modifier class for the given <paramref name="level"/>.
    /// </summary>
    public static string Modifier(LevelKey? level) => level switch
    {
        LevelKey.Beginner => "level--beginner",
        LevelKey.Intermediate => "level--intermediate",
        LevelKey.Advanced => "level--advanced",
        LevelKey.Expert => "level--expert",
        _ => "level--beginner"
    };
}
