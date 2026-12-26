namespace LibApp.Core.Policies;

/// <summary>
/// Правила валидации комнаты. Единая точка для Application (RoomValidatorAsync)
/// и клиентских черновиков (RoomDraft в Rooms.razor).
/// </summary>
public static class RoomPolicy
{
    public const int MaxNameLength = 100;

    /// <summary>Проверяет параметры комнаты. Возвращает коды ошибок для форматирования в UI.</summary>
    public static List<PolicyError> Validate(string? name)
    {
        var errors = new List<PolicyError>();

        if (string.IsNullOrWhiteSpace(name))
            errors.Add(new PolicyError(PolicyErrorCode.RoomNameRequired));
        else if (name.Length > MaxNameLength)
            errors.Add(new PolicyError(PolicyErrorCode.RoomNameTooLong, MaxNameLength));

        return errors;
    }
}
