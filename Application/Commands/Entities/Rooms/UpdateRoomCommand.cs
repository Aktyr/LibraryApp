namespace LibApp.Application.Commands.Entities.Rooms;

using LibApp.Core.DTO.Entities;

public class UpdateRoomCommand(
    IUnitOfWork unitOfWork,
    RoomValidatorAsync roomValidator,
    IRoomBookSynchronizer roomBookSynchronizer,
    IAuditService auditService,
    ILogger<UpdateRoomCommand> logger)
    : AuditedCreateOrUpdateCommand<UpdateRoomRequest, BasicCreateDeleteResponse>(unitOfWork, auditService)
{
    protected override async Task<(BasicCreateDeleteResponse Response, AuditEntry? Audit)> ExecuteCore(
        UpdateRoomRequest request, CancellationToken cancellationToken)
    {
        request.CreateRoomBookDTO ??= [];
        request.UpdateRoomBookDTO ??= [];

        var roomRepo = UnitOfWork.GetRepository<Room>();

        var room = (await roomRepo.GetAsync(
            r => r.Id == request.Id,
            cancellationToken: cancellationToken,
            includePaths: IncludePaths.Room.RoomBooksBook)).FirstOrDefault()
            ?? throw new RoomNotFoundException();

        // Валидация имени и проверка уникальности
        await ValidateRoomNameAsync(request.Name, cancellationToken);
        if (room.Name != request.Name && await IsNameTakenAsync(request.Name, cancellationToken))
            throw new RoomExistsException(request.Name);

        var oldName = room.Name;
        room.Name = request.Name;

        var diffLines = new List<string>();
        if (oldName != room.Name)
            diffLines.Add($"Переименована: «{oldName}» → «{room.Name}»");

        var bookRepo = UnitOfWork.GetRepository<Book>();

        // Удалённые книги (есть в комнате, но нет в UpdateRoomBookDTO)
        var updateIds = request.UpdateRoomBookDTO.Select(dto => dto.Id).ToHashSet();
        var removed = room.RoomBooks.Where(rb => !updateIds.Contains(rb.Id.Value)).ToList();
        foreach (var rb in removed)
            diffLines.Add($"Удалена книга «{rb.Book.Title}»");

        // Добавленные книги (CreateRoomBookDTO — новые связи)
        if (request.CreateRoomBookDTO.Count > 0)
        {
            var addedBookGuids = request.CreateRoomBookDTO.Select(dto => dto.BookId).ToList();
            var addedBooks = await bookRepo.GetAsync(b => addedBookGuids.Contains(b.Id.Value), cancellationToken);
            var bookDict = addedBooks.ToDictionary(b => b.Id.Value);

            foreach (var dto in request.CreateRoomBookDTO)
            {
                var title = bookDict.TryGetValue(dto.BookId, out var b) ? b.Title : $"[{dto.BookId}]";
                diffLines.Add($"Добавлена книга «{title}»: {dto.BookCount} экз.");
            }
        }

        // Изменённые количества (UpdateRoomBookDTO с отличным BookCount)
        foreach (var dto in request.UpdateRoomBookDTO)
        {
            var rb = room.RoomBooks.FirstOrDefault(r => r.Id.Value == dto.Id);
            if (rb != null && rb.BookCount != dto.BookCount)
            {
                diffLines.Add($"Изменено количество «{rb.Book.Title}»: {rb.BookCount} → {dto.BookCount}");
            }
        }

        // Синхронизация — до финального SaveChanges в базе. Новые/удалённые RoomBook
        // попадают в один SaveChanges вместе с переименованием и аудитом.
        await roomBookSynchronizer.SynchronizeAsync(
            room,
            request.CreateRoomBookDTO,
            request.UpdateRoomBookDTO,
            cancellationToken);

        var details = diffLines.Count > 0
            ? string.Join("\n", diffLines)
            : "Обновлена комната (без изменений)";

        var audit = new AuditEntry(
            AuditActionType.Update,
            nameof(Room),
            room.Id.Value,
            details);

        return (ResponseFactory.Updated<Room>(), audit);
    }

    private async Task ValidateRoomNameAsync(string name, CancellationToken ct)
    {
        var tempRoom = new Room { Name = name };
        var result = await roomValidator.ValidateAsync(tempRoom, ct);
        if (!result.IsValid)
            throw new LibValidationException { ExceptionDetails = result.Errors };
    }

    private async Task<bool> IsNameTakenAsync(string name, CancellationToken ct)
    {
        var repo = UnitOfWork.GetRepository<Room>();
        return await repo.AnyAsync(r => r.Name == name, ct);
    }
}