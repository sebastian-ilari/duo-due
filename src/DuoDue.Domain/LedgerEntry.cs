namespace DuoDue.Domain;

public abstract record LedgerEntry
{
    protected LedgerEntry(DateTimeOffset recordedAt)
    {
        RecordedAt = recordedAt;
    }

    public DateTimeOffset RecordedAt { get; }
}

internal static class AmountValidation
{
    public static void EnsurePositiveWithAtMostTwoDecimalPlaces(decimal amount, string parameterName)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, amount, "The amount must be positive.");
        }

        if (decimal.Round(amount, 2) != amount)
        {
            throw new ArgumentException("The amount must have no more than two decimal places.", parameterName);
        }
    }
}
