namespace DuoDue.Domain;

public sealed record Settlement
{
    public Settlement(Participant paidBy, Participant paidTo, decimal amount, DateTime date, Guid? id = null)
    {
        ParticipantValidation.EnsureDefined(paidBy, nameof(paidBy));
        ParticipantValidation.EnsureDefined(paidTo, nameof(paidTo));

        if (paidBy == paidTo)
        {
            throw new ArgumentException("A settlement must be between different participants.", nameof(paidTo));
        }

        AmountValidation.EnsurePositiveWithAtMostTwoDecimalPlaces(amount, nameof(amount));

        Id = id ?? Guid.NewGuid();
        PaidBy = paidBy;
        PaidTo = paidTo;
        Amount = amount;
        Date = date;
    }

    public Guid Id { get; }

    public Participant PaidBy { get; }

    public Participant PaidTo { get; }

    public decimal Amount { get; }

    public DateTime Date { get; }
}
