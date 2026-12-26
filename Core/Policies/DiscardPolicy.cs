namespace LibApp.Core.Policies;

public static class DiscardPolicy
{
    public const int MaxApprovedByNameLength = 100;
    public const int MaxReaderNameLength = 300;

    /// <summary>
    /// Проверяет параметры списания. Единая точка для DiscardBookCommand (списание из фонда)
    /// и ReturnBookCommand (списание возвращаемого экземпляра).
    /// </summary>
    /// <param name="availableCount">
    /// Сколько экземпляров доступно к списанию прямо сейчас. В сценарии возврата
    /// вызывающая сторона должна передать значение «как будто книга уже вернулась»:
    /// <c>AvailableCount + 1</c>.
    /// </param>
    /// <param name="approvedBy">ФИО утвердившего; null или пусто — проверка длины пропускается.</param>
    public static List<PolicyError> ValidateDiscard(
        int amount,
        int bookCount,
        int availableCount,
        decimal? compensation,
        DiscardReason? reason = null,
        string? approvedBy = null)
    {
        var errors = new List<PolicyError>();

        if (amount <= 0)
            errors.Add(new PolicyError(PolicyErrorCode.DiscardAmountMustBePositive));

        if (amount > bookCount)
            errors.Add(new PolicyError(PolicyErrorCode.DiscardAmountExceedsTotal, amount, bookCount));

        if (amount > availableCount)
            errors.Add(new PolicyError(
                PolicyErrorCode.DiscardAmountExceedsAvailable,
                amount,
                bookCount - availableCount,
                availableCount));

        if (reason == DiscardReason.Loss)
        {
            if (!compensation.HasValue || compensation.Value <= 0)
                errors.Add(new PolicyError(PolicyErrorCode.DiscardLossCompensationRequired));
        }

        if (compensation.HasValue && compensation.Value < 0)
            errors.Add(new PolicyError(PolicyErrorCode.DiscardCompensationNegative));

        if (!string.IsNullOrEmpty(approvedBy) && approvedBy.Length > MaxApprovedByNameLength)
            errors.Add(new PolicyError(PolicyErrorCode.DiscardApprovedByTooLong, MaxApprovedByNameLength));

        return errors;
    }
}
