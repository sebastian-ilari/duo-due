namespace DuoDue.Domain;

public sealed record Debt
{
    public Debt(Participant owedBy, Participant owedTo, decimal amount)
    {
        ParticipantValidation.EnsureDefined(owedBy, nameof(owedBy));
        ParticipantValidation.EnsureDefined(owedTo, nameof(owedTo));

        if (owedBy == owedTo)
        {
            throw new ArgumentException("A debt must be between different participants.", nameof(owedTo));
        }

        AmountValidation.EnsurePositiveWithAtMostTwoDecimalPlaces(amount, nameof(amount));

        OwedBy = owedBy;
        OwedTo = owedTo;
        Amount = amount;
    }

    public Participant OwedBy { get; }

    public Participant OwedTo { get; }

    public decimal Amount { get; }
}
