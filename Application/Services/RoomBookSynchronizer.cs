using LibApp.Application.Validation.Services;
using LibApp.Core.DTO.Entities;

namespace LibApp.Application.Services;

public class RoomBookSynchronizer : IRoomBookSynchronizer, IService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<RoomBookSynchronizer> _logger;
    private readonly IRoomBookSynchronizationValidator _validator;

    public RoomBookSynchronizer(
        IUnitOfWork unitOfWork,
        ILogger<RoomBookSynchronizer> logger,
        IRoomBookSynchronizationValidator validator)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
        _validator = validator;
    }

    public async Task SynchronizeAsync(
        Room room,
        ICollection<CreateRoomBookDTO> createDtos,
        ICollection<UpdateRoomBookDTO> updateDtos,
        CancellationToken cancellationToken = default)
    {
        if (room == null)
            throw new ArgumentNullException(nameof(room));

        createDtos ??= Array.Empty<CreateRoomBookDTO>();
        updateDtos ??= Array.Empty<UpdateRoomBookDTO>();

        var roomBookRepo = _unitOfWork.GetRepository<RoomBook>();

        // Если коллекция не загружена, загружаем её явно через репозиторий
        if (room.RoomBooks == null)
        {
            var loaded = await roomBookRepo.GetAsync(
                filter: rb => rb.Room.Id == room.Id,
                cancellationToken: cancellationToken,
                includePaths: IncludePaths.RoomBook.Book);
            room.RoomBooks = loaded.ToList();
        }

        var existingRoomBooks = room.RoomBooks.ToList();

        // Выполняем валидацию
        var validationResult = await _validator.ValidateAsync(
            room, createDtos, updateDtos, existingRoomBooks, cancellationToken);
        if (!validationResult.IsValid)
            throw new LibValidationException { ExceptionDetails = validationResult.Errors };

        // Подготовка данных
        var bookRepo = _unitOfWork.GetRepository<Book>();
        var existingDict = existingRoomBooks.ToDictionary(rb => rb.Id.Value);

        // Id записей, которые должны остаться (из UpdateRoomBookDTO)
        var requestedIds = updateDtos.Select(dto => dto.Id).ToHashSet();

        // Удаление записей, отсутствующих в запросе на обновление
        var toRemove = existingRoomBooks.Where(rb => !requestedIds.Contains(rb.Id.Value)).ToList();
        foreach (var rb in toRemove)
        {
            room.RoomBooks.Remove(rb);
            await roomBookRepo.RemoveAsync(rb, cancellationToken);
            _logger.LogDebug($"Удалена запись RoomBook с Id {rb.Id.Value} из комнаты {room.Id.Value}");
        }

        // Загрузка книг для новых записей (CreateRoomBookDTO)
        var createBookIds = createDtos.Select(d => new Id(d.BookId)).Distinct().ToList();
        var books = await bookRepo.GetAsync(b => createBookIds.Contains(b.Id), cancellationToken);
        var bookDict = books.ToDictionary(b => b.Id.Value);

        // Проверка, что все книги для новых записей найдены
        var missing = createBookIds.Select(id => id.Value).Except(bookDict.Keys).ToList();
        if (missing.Any())
            throw new LibValidationException
            {
                ExceptionDetails = missing.Select(id => $"Книга с Id {id} не найдена").ToList()
            };

        // Обновление существующих записей
        foreach (var dto in updateDtos)
        {
            if (!existingDict.TryGetValue(dto.Id, out var existing))
                continue;

            var book = existing.Book;

            // Уменьшать BookCount можно только до суммы Borrowed + Reserved:
            // иначе инвариант Borrowed + Reserved <= BookCount нарушится и БД отклонит
            // UPDATE с 500-й ошибкой. Проверяем здесь, чтобы вернуть понятное 400.
            var minBookCount = existing.BorrowedCount + existing.ReservedCount;
            if (dto.BookCount < minBookCount)
                throw new LibValidationException
                {
                    ExceptionDetails =
                    [
                        PolicyErrorFormatter.Format(RoomBookErrors.BookCountLessThanBorrowedAndReserved(
                            dto.BookCount, existing.BorrowedCount, existing.ReservedCount, dto.Id))
                    ]
                };

            existing.BookCount = dto.BookCount;
            existing.Book = book;
            _logger.LogDebug($"Обновлена RoomBook {existing.Id.Value} с количеством {dto.BookCount}");
        }

        // Создание новых записей
        foreach (var dto in createDtos)
        {
            var book = bookDict[dto.BookId];

            var newRoomBook = new RoomBook
            {
                Id = new Id(Guid.NewGuid()),
                Book = book,
                Room = room,
                BookCount = dto.BookCount,
                BorrowedCount = 0
            };
            room.RoomBooks.Add(newRoomBook);
            _logger.LogDebug($"Создана новая RoomBook {newRoomBook.Id.Value} для книги {book.Id.Value}");
        }
    }
}