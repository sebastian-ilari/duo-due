namespace DuoDue.Domain;

public enum User : byte
{
    Effro = 1,
    Seb = 2
}

internal static class UserValidation
{
    public static void EnsureDefined(User user, string parameterName)
    {
        if (!Enum.IsDefined(user))
        {
            throw new ArgumentOutOfRangeException(parameterName, user, "The user is not configured.");
        }
    }
}
