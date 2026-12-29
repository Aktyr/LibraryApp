using LibApp.Core.DTO.Entities;

namespace LibApp.Application.Validation.Services;

public class RoomBookSynchronizationValidator : IRoomBookSynchronizationValidator, IValidator
{
    public Task<ValidationResponse> ValidateAsync(
        Room room,
        ICollection<CreateRoomBookDTO> createDtos,
        ICollection<UpdateRoomBookDTO> updateDtos,
        ICollection<RoomBook> existingRoomBooks,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();
        var policyErrors = new List<PolicyError>();

        if (room == null)
            errors.Add("Комната не может быть null");

        createDtos ??= Array.Empty<CreateRoomBookDTO>();
        updateDtos ??= Array.Empty<UpdateRoomBookDTO>();

        // Проверка отрицательного количества
        foreach (var dto in createDtos)
            if (dto.BookCount < 0)
                errors.Add($"Количество книг не может быть отрицательным (BookId: {dto.BookId})");
        foreach (var dto in updateDtos)
            if (dto.BookCount < 0)
                errors.Add($"Количество книг не может быть отрицательным (Id: {dto.Id})");

        // Проверка дубликатов BookId среди новых записей
        var duplicateBookIds = createDtos
            .GroupBy(d => d.BookId)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        foreach (var dup in duplicateBookIds)
            errors.Add($"Книга с Id {dup} указана несколько раз в списке новых записей");

        // Для существующих записей проверяем BookCount (книга не меняется, только количество)
        var existingDict = existingRoomBooks.ToDictionary(rb => rb.Id.Value);
        foreach (var dto in updateDtos)
        {
            if (existingDict.TryGetValue(dto.Id, out var existing))
            {
                var minBookCount = existing.BorrowedCount + existing.ReservedCount;
                if (dto.BookCount < minBookCount)
                    policyErrors.Add(RoomBookErrors.BookCountLessThanBorrowedAndReserved(
                        dto.BookCount, existing.BorrowedCount, existing.ReservedCount, dto.Id));
            }
        }

        // Для новых записей запрещаем добавлять книгу, которая уже есть в комнате
        var existingBookIds = existingRoomBooks.Select(rb => rb.Book.Id.Value).ToHashSet();
        var newBookIds = createDtos.Select(d => d.BookId).ToHashSet();

        foreach (var bookId in newBookIds)
        {
            if (existingBookIds.Contains(bookId))
                errors.Add($"Книга с Id {bookId} уже присутствует в комнате. Используйте существующую запись (укажите Id) для изменения количества.");
        }

        errors.AddRange(PolicyErrorFormatter.FormatAll(policyErrors));

        return Task.FromResult(new ValidationResponse(!errors.Any(), errors) { PolicyErrors = policyErrors });
    }
}
