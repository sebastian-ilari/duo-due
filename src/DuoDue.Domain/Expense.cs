namespace DuoDue.Domain;

/// <summary>An expense whose rounded half-amount is owed to the participant who paid it.</summary>
public sealed record Expense : LedgerEntry
{
    public Expense(string description, decimal amount, Participant paidBy, DateTime recordedAt, Guid? id = null)
        : base(recordedAt, id ?? Guid.NewGuid())
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("A description is required.", nameof(description));
        }

        if (description.Length > 50)
        {
            throw new ArgumentException("The description cannot exceed 50 characters.", nameof(description));
        }

        AmountValidation.EnsurePositiveWithAtMostTwoDecimalPlaces(amount, nameof(amount));
        ParticipantValidation.EnsureDefined(paidBy, nameof(paidBy));

        Description = description;
        Amount = amount;
        PaidBy = paidBy;
    }

    public string Description { get; }

    public decimal Amount { get; }

    public Participant PaidBy { get; }
}
