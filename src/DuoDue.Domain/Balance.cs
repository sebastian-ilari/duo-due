namespace DuoDue.Domain;

public sealed record Balance
{
    public Balance(User owedBy, User owedTo, decimal amount)
    {
        UserValidation.EnsureDefined(owedBy, nameof(owedBy));
        UserValidation.EnsureDefined(owedTo, nameof(owedTo));

        if (owedBy == owedTo)
        {
            throw new ArgumentException("A balance must be between different users.", nameof(owedTo));
        }

        AmountValidation.EnsurePositiveWithAtMostTwoDecimalPlaces(amount, nameof(amount));

        OwedBy = owedBy;
        OwedTo = owedTo;
        Amount = amount;
    }

    public User OwedBy { get; }

    public User OwedTo { get; }

    public decimal Amount { get; }
}
