namespace LibApp.Core.Policies;

public static class UserPolicy
{
    public const int MaxNameLength = 100;
    public const int MaxContactInfoLength = 200;

    public static List<PolicyError> ValidateNameAndContact(
        string? lastName,
        string? firstName,
        string? middleName,
        string? contactInfo)
    {
        var errors = new List<PolicyError>();

        if (string.IsNullOrWhiteSpace(lastName))
            errors.Add(new(PolicyErrorCode.UserLastNameRequired));
        else if (lastName.Length > MaxNameLength)
            errors.Add(new PolicyError(PolicyErrorCode.UserLastNameTooLong, MaxNameLength));

        if (string.IsNullOrWhiteSpace(firstName))
            errors.Add(new(PolicyErrorCode.UserFirstNameRequired));
        else if (firstName.Length > MaxNameLength)
            errors.Add(new PolicyError(PolicyErrorCode.UserFirstNameTooLong, MaxNameLength));

        if (middleName?.Length > MaxNameLength)
            errors.Add(new PolicyError(PolicyErrorCode.UserMiddleNameTooLong, MaxNameLength));

        if (string.IsNullOrWhiteSpace(contactInfo))
            errors.Add(new(PolicyErrorCode.UserContactRequired));
        else if (contactInfo.Length > MaxContactInfoLength)
            errors.Add(new PolicyError(PolicyErrorCode.UserContactTooLong, MaxContactInfoLength));

        return errors;
    }
}
