namespace DuoDue.Infrastructure.Persistence;

public sealed class ExpenseEntry
{
    public Guid Id { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public Guid PaidById { get; set; }

    public Participant PaidBy { get; set; } = null!;

    public DateTimeOffset OccurredAt { get; set; }

    public ExpenseEntryType Type { get; set; }
}

public enum ExpenseEntryType
{
    Expense,
    Settlement
}
