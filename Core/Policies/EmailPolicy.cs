namespace LibApp.Core.Policies;

public static class EmailPolicy
{
    /// <summary>Максимальная длина email, синхронизирована с UserConfiguration.HasMaxLength(200).</summary>
    public const int MaxLength = 200;
    public static bool IsValid(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        try
        {
            var addr = new MailAddress(email);
            return addr.Address == email;
        }
        catch
        {
            return false;
        }
    }

    public static List<PolicyError> Validate(string? email)
    {
        var errors = new List<PolicyError>();
        if (string.IsNullOrWhiteSpace(email))
            errors.Add(new PolicyError(PolicyErrorCode.EmailRequired));
        else if (email.Length > MaxLength)
            errors.Add(new PolicyError(PolicyErrorCode.EmailTooLong, MaxLength));
        else if (!IsValid(email))
            errors.Add(new PolicyError(PolicyErrorCode.EmailInvalid));

        return errors;
    }
}
