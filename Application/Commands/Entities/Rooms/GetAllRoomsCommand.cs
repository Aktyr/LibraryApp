using LibApp.Core.DTO.Entities;
using LibApp.Core.Responses.Entities;
using LibApp.Core.Requests.Entities.Room;

namespace LibApp.Application.Commands.Entities.Rooms;

public class GetAllRoomsCommand(IUnitOfWork unitOfWork)
    : IGetQuery<GetAllRoomsRequest, RoomListResponse>, ICommand
{
    public async Task<RoomListResponse> Execute(
        GetAllRoomsRequest request, CancellationToken cancellationToken)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize < 1 ? 20 : Math.Min(request.PageSize, 200);

        var roomRepo = unitOfWork.GetRepository<Room>();
        var roomBookRepo = unitOfWork.GetRepository<RoomBook>();

        // Фильтр по названию комнаты
        Expression<Func<Room, bool>>? filter = null;
        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var q = request.Query.ToLower();
            filter = r => r.Name.ToLower().Contains(q);
        }

        var totalCount = await roomRepo.CountAsync(filter, cancellationToken);

        var rooms = await roomRepo.GetWithoutTrackingAsync(
            filter: filter,
            orderBy: q => q.OrderBy(r => r.Name),
            skip: (pageNumber - 1) * pageSize,
            take: pageSize,
            cancellationToken: cancellationToken);

        // Агрегированные счётчики по RoomBook для загруженных комнат
        // Загружаем все RoomBook в память (20 000 строк — мелочь), группируем в памяти.
        // Это быстрее и надёжнее, чем Include+загрузка всех RoomBook с навигациями.
        var roomIds = rooms.Select(r => r.Id.Value).ToHashSet();
        var roomStats = await roomBookRepo.ExecuteQueryAsync(
            query => query.Select(rb => new { rb.RoomId, rb.BookCount, rb.BorrowedCount }),
            cancellationToken);

        var statsDict = roomStats
            .Where(x => roomIds.Contains(x.RoomId.Value))
            .GroupBy(x => x.RoomId.Value)
            .ToDictionary(g => g.Key, g => new
            {
                TotalBooks = g.Sum(x => x.BookCount),
                BorrowedCount = g.Sum(x => x.BorrowedCount)
            });

        var roomListDtos = rooms.Select(r =>
        {
            var stat = statsDict.TryGetValue(r.Id.Value, out var s) ? s : null;
            return new RoomListDTO
            {
                Id = r.Id.Value,
                Name = r.Name,
                TotalBooks = stat?.TotalBooks ?? 0,
                BorrowedCount = stat?.BorrowedCount ?? 0
            };
        }).ToArray();

        return new RoomListResponse(
            "Ok",
            $"Found {roomListDtos.Length} rooms. Total: {totalCount}.",
            roomListDtos,
            totalCount);
    }
}
