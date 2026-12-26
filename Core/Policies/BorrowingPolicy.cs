namespace LibApp.Core.Policies;

public static class BorrowingPolicy
{
    public static List<PolicyError> ValidateBorrow(int borrowDays, int minDays, int maxDays)
    {
        var errors = new List<PolicyError>();
        if (borrowDays < minDays || borrowDays > maxDays)
            errors.Add(new PolicyError(PolicyErrorCode.BorrowingDaysOutOfRange, minDays, maxDays));
        return errors;
    }

    public static List<PolicyError> ValidateExtend(int currentExtendedDays, int extraDays, int maxExtendDays)
    {
        var errors = new List<PolicyError>();
        if (extraDays <= 0)
            errors.Add(new PolicyError(PolicyErrorCode.BorrowingExtraDaysMustBePositive));
        else if (currentExtendedDays + extraDays > maxExtendDays)
        {
            var available = maxExtendDays - currentExtendedDays;
            errors.Add(new PolicyError(
                PolicyErrorCode.BorrowingExtendLimitExceeded,
                maxExtendDays,
                currentExtendedDays,
                available));
        }
        return errors;
    }
}
