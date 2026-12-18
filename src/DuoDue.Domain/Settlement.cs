namespace DuoDue.Domain;

public sealed record Settlement
{
    public Settlement(        User paidBy, User paidTo, decimal amount, DateTime date, Guid? id = null)
    {
        UserValidation.EnsureDefined(paidBy, nameof(paidBy));
        UserValidation.EnsureDefined(paidTo, nameof(paidTo));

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

    public User PaidBy { get; }

    public User PaidTo { get; }

    public decimal Amount { get; }

    public DateTime Date { get; }
}
