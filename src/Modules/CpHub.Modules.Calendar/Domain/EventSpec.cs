using System.Linq.Expressions;
using CpHub.Contracts;

namespace CpHub.Modules.Calendar.Domain;

/// <summary>
/// Specification pattern (spec 8.5): small filters combined into ONE expression, so with EF Core the whole
/// filter runs in MySQL; with the in-memory store it is compiled once.
/// </summary>
internal sealed class EventSpec(Expression<Func<CalendarEvent, bool>> expression)
{
    public Expression<Func<CalendarEvent, bool>> ToExpression() => expression;

    public static EventSpec Any() => new(_ => true);
    public static EventSpec Published() => new(e => e.Status == EventStatus.Published);
    public static EventSpec Mode(EventMode mode) => new(e => e.Mode == mode);

    /// <summary>Events overlapping [fromUtc, toUtc).</summary>
    public static EventSpec Between(DateTime fromUtc, DateTime toUtc) => new(e => e.StartUtc < toUtc && e.EndUtc >= fromUtc);

    public static EventSpec FromSources(IReadOnlyCollection<int> sourceIds)
        => sourceIds.Count == 0 ? Any() : new(e => sourceIds.Contains(e.SourceId));

    /// <summary>"My calendar": from a followed source, or an event I registered for.</summary>
    public static EventSpec FollowedBy(IReadOnlyCollection<int> followedSourceIds, IReadOnlyCollection<int> registeredEventIds)
        => new(e => followedSourceIds.Contains(e.SourceId) || registeredEventIds.Contains(e.Id));

    public EventSpec And(EventSpec other)
    {
        // Rewrite the second lambda onto the first one's parameter (EF Core translates this; Invoke it may not).
        var p = expression.Parameters[0];
        var right = new ReplaceParameter(other.ToExpression().Parameters[0], p).Visit(other.ToExpression().Body);
        return new EventSpec(Expression.Lambda<Func<CalendarEvent, bool>>(Expression.AndAlso(expression.Body, right), p));
    }

    private sealed class ReplaceParameter(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
