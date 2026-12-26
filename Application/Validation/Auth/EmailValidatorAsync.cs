namespace LibApp.Application.Validation.Auth;

public class EmailValidatorAsync : IValidator
{
    public Task<ValidationResponse> ValidateAsync(string email, CancellationToken cancellationToken = default)
        => Task.FromResult(ValidationResponse.FromPolicyErrors(EmailPolicy.Validate(email)));
}
