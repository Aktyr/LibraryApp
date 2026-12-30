namespace LibApp.Core.Requests.Entities.Room;

/// <summary>Запрос списка комнат с пагинацией и поиском.</summary>
public class GetAllRoomsRequest : IGetRequest
{
    public string? Query { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
