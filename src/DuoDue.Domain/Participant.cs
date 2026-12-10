namespace DuoDue.Domain;

public enum Participant : byte
{
    Effro,
    Seb
}

internal static class ParticipantValidation
{
    public static void EnsureDefined(Participant participant, string parameterName)
    {
        if (!Enum.IsDefined(participant))
        {
            throw new ArgumentOutOfRangeException(parameterName, participant, "The participant is not configured.");
        }
    }
}
