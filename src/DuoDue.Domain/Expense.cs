namespace DuoDue.Domain;

/// <summary>An expense whose rounded half-amount is owed to the participant who paid it.</summary>
public sealed record Expense
{
    public Expense(
        string description,
        decimal amount,
        Participant paidBy,
        DateTime recordedAt,
        Guid? id = null,
        Guid? settlementId = null)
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

        Id = id ?? Guid.NewGuid();
        Description = description;
        Amount = amount;
        PaidBy = paidBy;
        RecordedAt = recordedAt;
        SettlementId = settlementId;
    }

    public Guid Id { get; }

    public string Description { get; }

    public decimal Amount { get; }

    public Participant PaidBy { get; }

    public DateTime RecordedAt { get; }

    public Guid? SettlementId { get; }

    internal Expense AssociateWithSettlement(Guid settlementId)
    {
        return new Expense(Description, Amount, PaidBy, RecordedAt, Id, settlementId);
    }
}
