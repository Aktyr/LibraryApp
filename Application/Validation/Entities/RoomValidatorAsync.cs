namespace LibApp.Application.Validation.Entities;

public class RoomValidatorAsync : IValidator
{
    public Task<ValidationResponse> ValidateAsync(Room room, CancellationToken cancellationToken = default)
        => Task.FromResult(ValidationResponse.FromPolicyErrors(RoomPolicy.Validate(room.Name)));
}
