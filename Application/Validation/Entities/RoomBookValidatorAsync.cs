using LibApp.Core.Policies;

namespace LibApp.Application.Validation.Entities;

public class RoomBookValidatorAsync : IValidator
{
    public async Task<ValidationResponse> ValidateAsync(RoomBook roomBook, CancellationToken cancellationToken = default)
    {
        var policyErrors = new List<PolicyError>();

        if (roomBook.BookCount < 0)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.RoomBookCountNegative));
        }

        if (roomBook.Room == null)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.RoomRequired));
        }

        if (roomBook.Book == null)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.BookRequired));
        }

        //if (roomBook.BookCount > 1000)
        //    policyErrors.Add(new PolicyError(PolicyErrorCode.RoomBookCountExceedsMax));

        var errors = PolicyErrorFormatter.FormatAll(policyErrors);

        await Task.CompletedTask;

        return new ValidationResponse(!errors.Any(), errors) { PolicyErrors = policyErrors };
    }
}
