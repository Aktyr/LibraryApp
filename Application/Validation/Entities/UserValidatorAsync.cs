namespace LibApp.Application.Validation.Entities;

public class UserValidatorAsync : IValidator
{
    public Task<ValidationResponse> ValidateEmailAsync(string email, CancellationToken ct = default)
        => Task.FromResult(ValidationResponse.FromPolicyErrors(EmailPolicy.Validate(email)));

    public Task<ValidationResponse> ValidatePasswordAsync(string password)
        => Task.FromResult(ValidationResponse.FromPolicyErrors(PasswordPolicy.Validate(password)));

    public Task<ValidationResponse> ValidateNameAndContactAsync(string lastName, string firstName, string middleName, string contactInfo)
        => Task.FromResult(ValidationResponse.FromPolicyErrors(
            UserPolicy.ValidateNameAndContact(lastName, firstName, middleName, contactInfo)));

    public Task<ValidationResponse> ValidateAllAsync(
        string email,
        string password,
        string lastName,
        string firstName,
        string middleName,
        string contactInfo,
        CancellationToken ct = default)
    {
        var errors = new List<PolicyError>();
        errors.AddRange(EmailPolicy.Validate(email));
        errors.AddRange(PasswordPolicy.Validate(password));
        errors.AddRange(UserPolicy.ValidateNameAndContact(lastName, firstName, middleName, contactInfo));

        return Task.FromResult(ValidationResponse.FromPolicyErrors(errors));
    }
}
