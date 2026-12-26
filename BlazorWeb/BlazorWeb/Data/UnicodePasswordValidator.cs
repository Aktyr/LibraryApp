namespace BlazorWeb.Data;

/// <summary>
/// Замена стандартного Identity PasswordValidator. Правила — из <see cref="PasswordPolicy"/> (SSOT),
/// здесь только маппинг в <see cref="IdentityError"/>.
///
/// Стандартный Microsoft.AspNetCore.Identity.PasswordValidator на .NET 10 ложно отклоняет
/// кириллические пароли ("Пароль123!"): использует char.IsLower/IsUpper, которые для не-ASCII
/// работают не так, как ожидается. <see cref="PasswordPolicy"/> использует regex \p{Ll}/\p{Lu},
/// что корректно для любого алфавита.
///
/// PolicyErrorCode.PasswordTooLong НЕ маппится в IdentityError: Identity не поддерживает
/// максимальную длину пароля. Правило MaxLength живёт в PasswordPolicy и проверяется
/// отдельно в UserService.CreateUserAsync.
/// </summary>
public class UnicodePasswordValidator : IPasswordValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(
        UserManager<ApplicationUser> manager,
        ApplicationUser user,
        string? password)
    {
        var errors = PasswordPolicy.Validate(password)
            .Where(e => e.Code is not PolicyErrorCode.PasswordTooLong)
            .ToList();

        if (errors.Count == 0)
            return Task.FromResult(IdentityResult.Success);

        return Task.FromResult(IdentityResult.Failed(
            errors.Select(MapToIdentityError).ToArray()));
    }

    private static IdentityError MapToIdentityError(PolicyError error) => new()
    {
        Code = ToIdentityCode(error.Code),
        Description = PolicyErrorFormatter.Format(error)
    };

    /// <summary>
    /// Коды для IdentityError.Code — через nameof, чтобы не разъезжаться с IdentityErrorDescriber.
    /// Своего PasswordTooLong здесь нет — это правило Identity не поддерживает.
    /// </summary>
    private static class IdentityPasswordCodes
    {
        public static readonly string TooShort = nameof(IdentityErrorDescriber.PasswordTooShort);
        public static readonly string RequiresUpper = nameof(IdentityErrorDescriber.PasswordRequiresUpper);
        public static readonly string RequiresLower = nameof(IdentityErrorDescriber.PasswordRequiresLower);
        public static readonly string RequiresDigit = nameof(IdentityErrorDescriber.PasswordRequiresDigit);
        public static readonly string RequiresNonAlphanumeric = nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric);
    }

    private static string ToIdentityCode(PolicyErrorCode code) => code switch
    {
        PolicyErrorCode.PasswordRequired or PolicyErrorCode.PasswordTooShort => IdentityPasswordCodes.TooShort,
        PolicyErrorCode.PasswordRequiresUpper => IdentityPasswordCodes.RequiresUpper,
        PolicyErrorCode.PasswordRequiresLower => IdentityPasswordCodes.RequiresLower,
        PolicyErrorCode.PasswordRequiresDigit => IdentityPasswordCodes.RequiresDigit,
        PolicyErrorCode.PasswordRequiresNonAlphanumeric => IdentityPasswordCodes.RequiresNonAlphanumeric,
        PolicyErrorCode.PasswordTooLong => throw new InvalidOperationException(
            "PolicyErrorCode.PasswordTooLong должен быть отфильтрован до маппинга в Identity: " +
            "Identity не поддерживает максимальную длину пароля."),
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown password policy code")
    };
}
