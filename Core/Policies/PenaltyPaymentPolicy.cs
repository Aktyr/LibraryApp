namespace LibApp.Core.Policies;

/// <summary>
/// Правила оплаты штрафа за просрочку. Частичные оплаты не поддерживаются:
/// сумма всегда равна полной сумме штрафа, на одну выдачу — не более одного платежа.
/// </summary>
public static class PenaltyPaymentPolicy
{
    public const int MaxNotesLength = 500;

    /// <summary>
    /// Проверяет параметры оплаты. Возвращает коды ошибок; пустой список — оплата допустима.
    /// </summary>
    /// <param name="penalty">Начисленный штраф. null или 0 — платить нечего.</param>
    /// <param name="returnDate">Дата возврата книги. null — книга ещё на руках, штраф может вырасти.</param>
    /// <param name="hasExistingPayment">Признак того, что штраф уже оплачен.</param>
    public static List<PolicyError> Validate(
    decimal? penalty,
    DateTime? returnDate,
    bool hasExistingPayment)
    {
        var errors = new List<PolicyError>();

        if (!penalty.HasValue || penalty.Value <= 0)
            errors.Add(new PolicyError(PolicyErrorCode.PenaltyPaymentNoPenalty));
        else if (returnDate == null)
            errors.Add(new PolicyError(PolicyErrorCode.PenaltyPaymentBookNotReturned));
        else if (hasExistingPayment)
            errors.Add(new PolicyError(PolicyErrorCode.PenaltyPaymentAlreadyPaid));

        return errors;
    }
}
