namespace LibApp.Core.Responses.Entities;

/// <summary>
/// Ответ со списком пользователей. <see cref="TotalCount"/> — общее количество
/// совпадений по фильтрам, независимо от пагинации; <c>Users</c> — текущая страница.
/// </summary>
public record UserResponse(
    string Status,
    string Message,
    UserDTO[] Users,
    int TotalCount = 0) : IGetResponse;
