namespace DuoDue.Infrastructure.Persistence;

public sealed class Participant
{
    public Guid Id { get; set; }

    public string DisplayName { get; set; } = string.Empty;
}
