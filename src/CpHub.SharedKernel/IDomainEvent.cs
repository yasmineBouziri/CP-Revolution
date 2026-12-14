namespace CpHub.SharedKernel;

public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}