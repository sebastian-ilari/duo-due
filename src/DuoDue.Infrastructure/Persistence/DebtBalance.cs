namespace DuoDue.Infrastructure.Persistence;

public sealed class DebtBalance
{
    public short Id { get; set; }

    // Positive means Effro owes Seb; negative means Seb owes Effro.
    public decimal Amount { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
