using LibApp.Core.Enums;

namespace LibApp.Core.DTO.Settings;

public record BorrowingSettingsDTO
{
    public int MaxBooksPerUser { get; init; }
    public int MaxExtendDeadlineDays { get; init; }
    public int MinBorrowDays { get; init; }
    public int MaxBorrowDays { get; init; }
    public int ReserveHoldHours { get; init; }
    public int MaxActiveRequestsPerUser { get; init; }
    public PageSize PageSize { get; init; } = PageSize.Medium;
}
