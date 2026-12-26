namespace LibApp.Application.Validation.Services;

/// <summary>
/// Фабрики ошибок для RoomBook.
/// Держим в одном месте — валидатор и синхронизатор шлют одно и то же.
/// </summary>
public static class RoomBookErrors
{
    public static PolicyError BookCountLessThanBorrowedAndReserved(
        int bookCount, int borrowedCount, int reservedCount, Guid roomBookId)
            => new(PolicyErrorCode.RoomBookCountLessThanBorrowedAndReserved,
                bookCount, borrowedCount, reservedCount, roomBookId);
}
