namespace WebAPI.Endpoints.HybridAPI.Groups;

[Tags("Rooms")]
[Route("/api/rooms")]
[EnumAuthorize(UserRole.Admin, UserRole.Librarian)]
public class RoomEndpoints : EndpointBase
{
    [HttpGet]
    [EnumAuthorize(UserRole.Reader)]
    public async Task<IResult> GetAll(
        [FromQuery] string? query,
        [FromQuery] int? pageNumber,
        [FromQuery] int? pageSize,
        GetAllRoomsCommand command, CancellationToken ct)
    {
        var request = new GetAllRoomsRequest
        {
            Query = query,
            PageNumber = pageNumber ?? 1,
            PageSize = pageSize ?? 20
        };
        return Results.Ok(await command.Execute(request, ct));
    }

    /// <summary>
    /// Страница экземпляров, доступных для выдачи. Используется модалкой
    /// «Доступные книги» в профиле читателя вместо полной выгрузки комнат и книг.
    /// </summary>
    [HttpGet("available-books")]
    public async Task<IResult> GetAvailableBooks(
        [FromQuery] Guid? userId,
        [FromQuery] string? query,
        [FromQuery] string? sortBy,
        [FromQuery] bool? sortDescending,
        [FromQuery] int? pageNumber,
        [FromQuery] int? pageSize,
        GetAvailableRoomBooksCommand command,
        CancellationToken ct)
    {
        var request = new GetAvailableRoomBooksRequest
        {
            UserId = userId,
            Query = query,
            SortBy = sortBy ?? "title",
            SortDescending = sortDescending ?? false,
            PageNumber = pageNumber ?? 1,
            PageSize = pageSize ?? 20
        };

        return Results.Ok(await command.Execute(request, ct));
    }

    [HttpGet("{id:guid}")]
    [EnumAuthorize(UserRole.Reader)]
    public async Task<IResult> GetById(Guid id, GetRoomCommand command, CancellationToken ct) => Results.Ok(await command.Execute(new GetRoomRequest { Id = new Id(id) }, ct));

    [HttpPost]
    public async Task<IResult> Create(CreateRoomCommand command, CreateRoomRequest request, CancellationToken ct) => Results.Ok(await command.Execute(request, ct));

    [HttpPut]
    public async Task<IResult> Update(UpdateRoomCommand command, UpdateRoomRequest request, CancellationToken ct) => Results.Ok(await command.Execute(request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IResult> Delete(Guid id, DeleteRoomCommand command, CancellationToken ct) => Results.Ok(await command.Execute(new DeleteRoomRequest { Id = new Id(id) }, ct));
}
