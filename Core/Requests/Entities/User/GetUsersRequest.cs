namespace LibApp.Core.Requests.Entities.User;

/// <summary>
/// Параметры серверной страницы пользователей: поиск, фильтры и сортировка
/// выполняются в БД, ответ содержит только одну страницу.
/// </summary>
public class GetUsersRequest : IGetRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;

    /// <summary>Поиск по ФИО, email и контактной информации.</summary>
    public string? Query { get; set; }

    public UserRole? Role { get; set; }
    public SubscriptionStatus? Status { get; set; }

    /// <summary>Фильтр по ближайшему возврату (количество дней).</summary>
    public int? NearestReturn { get; set; }

    /// <summary>Оператор фильтра по ближайшему возврату (> , < , = ).</summary>
    public string? NearestReturnOperator { get; set; }

    /// <summary>Поле сортировки: name (по умолчанию), email, role, status.</summary>
    public string? SortBy { get; set; } = "name";

    public bool SortDescending { get; set; }
}
