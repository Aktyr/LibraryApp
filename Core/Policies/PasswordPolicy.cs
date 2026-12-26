namespace LibApp.Core.Policies;

public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 100;

    /// <summary>
    /// Проверяет пароль и возвращает структурированные ошибки (код + аргументы).
    /// Валидация останавливается на первой ошибке — семантика else if сохранена.
    /// </summary>
    public static List<PolicyError> Validate(string? password)
    {
        var errors = new List<PolicyError>();

        if (string.IsNullOrWhiteSpace(password))
        {
            errors.Add(new PolicyError(PolicyErrorCode.PasswordRequired));
            return errors;
        }

        if (password.Length < MinLength)
            errors.Add(new PolicyError(PolicyErrorCode.PasswordTooShort, MinLength));
        else if (password.Length > MaxLength)
            errors.Add(new PolicyError(PolicyErrorCode.PasswordTooLong));
        else if (!Regex.IsMatch(password, @"\p{Lu}"))
            errors.Add(new PolicyError(PolicyErrorCode.PasswordRequiresUpper));
        else if (!Regex.IsMatch(password, @"\p{Ll}"))
            errors.Add(new PolicyError(PolicyErrorCode.PasswordRequiresLower));
        else if (!Regex.IsMatch(password, @"[0-9]"))
            errors.Add(new PolicyError(PolicyErrorCode.PasswordRequiresDigit));
        else if (!Regex.IsMatch(password, @"[!@#$%^&*(),.?"":{}|<>]"))
            errors.Add(new PolicyError(PolicyErrorCode.PasswordRequiresNonAlphanumeric));

        return errors;
    }
}
