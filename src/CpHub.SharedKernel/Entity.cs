namespace CpHub.SharedKernel;

public abstract class Entity
{
    public int Id { get; protected set; }
    public DateTime CreatedAt { get; set; }   // UTC
    public DateTime UpdatedAt { get; set; }   // UTC
}