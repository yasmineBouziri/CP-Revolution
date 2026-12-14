namespace CpHub.Contracts;

public enum LevelKey { Beginner = 1, Intermediate = 2, Advanced = 3, Expert = 4 }
public enum TopicTier { Basics = 1, Core = 2, Advanced = 3 }
public enum Mastery { Unknown, Weak, Ok, Strong }
public enum Verdict { Pending, Accepted, WrongAnswer, TimeLimit, RuntimeError, CompilationError }
public enum SavedItemKind { Post, Resource, Lesson, Problem }
public enum EventMode { Online, Onsite }
public enum PostKind { Question, Problem, Resource, Tip }

public static class Roles
{
    public const string Member = "Member";
    public const string Kid = "Kid";
    public const string Mentor = "Mentor";
    public const string Organizer = "Organizer";
    public const string Admin = "Admin";
}

public static class WidgetSlots
{
    public const string LearnSide = "learn.side";
    public const string LessonMargin = "lesson.margin";
    public const string ProfileSide = "profile.side";
    public const string ProfileMain = "profile.main";
    public const string CommunitySide = "community.side";
    public const string AdminCards = "admin.cards";
}