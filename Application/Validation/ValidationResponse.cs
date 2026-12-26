namespace LibApp.Application.Validation;

public record ValidationResponse(bool IsValid, List<string> Errors)
{
    public ValidationResponse() : this(false, new List<string>()) { }

    /// <summary>
    /// Исходные ошибки политик (коды + аргументы) до форматирования в текст.
    /// Позволяет тестам и вызывающему коду проверять коды, а не строки.
    /// </summary>
    public List<PolicyError> PolicyErrors { get; init; } = [];

    public static ValidationResponse FromPolicyErrors(IEnumerable<PolicyError> policyErrors)
    {
        var list = policyErrors.ToList();
        return new ValidationResponse(list.Count == 0, PolicyErrorFormatter.FormatAll(list))
        {
            PolicyErrors = list
        };
    }
}
