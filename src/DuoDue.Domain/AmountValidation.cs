namespace DuoDue.Domain;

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
