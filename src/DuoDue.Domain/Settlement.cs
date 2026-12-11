namespace DuoDue.Domain;

public sealed record Settlement : LedgerEntry
{
    public Settlement(Participant paidBy, Participant paidTo, decimal amount, DateTime recordedAt, Guid? id = null)
        : base(recordedAt, id ?? Guid.NewGuid())
    {
        ParticipantValidation.EnsureDefined(paidBy, nameof(paidBy));
        ParticipantValidation.EnsureDefined(paidTo, nameof(paidTo));

        if (paidBy == paidTo)
        {
            throw new ArgumentException("A settlement must be between different participants.", nameof(paidTo));
        }

        AmountValidation.EnsurePositiveWithAtMostTwoDecimalPlaces(amount, nameof(amount));

        PaidBy = paidBy;
        PaidTo = paidTo;
        Amount = amount;
    }

    public Participant PaidBy { get; }

    public Participant PaidTo { get; }

    public decimal Amount { get; }
}
