namespace CpHub.SharedKernel;

public interface IClock
{
    DateTime UtcNow { get; }
    DateOnly TunisToday { get; }   // streak days use Africa/Tunis midnight
}