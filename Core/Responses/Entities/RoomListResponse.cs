namespace LibApp.Core.Responses.Entities;

/// <summary>Ответ со списком комнат для отображения в гриде.</summary>
public record RoomListResponse(string Status, string Message, RoomListDTO[] Rooms, int TotalCount) : IGetResponse;
