namespace LibApp.Core.DTO.Reports;

public record UserActivityReportDTO
{
    public Guid UserId { get; init; }
    public string FullName { get; init; } = default!;
    public string Email { get; init; } = default!;
    public int TotalBorrowedCount { get; init; }    // Всего брал книг
    public int CurrentBorrowedCount { get; init; }  // Сейчас на руках
    public decimal? TotalPenalty { get; init; }     // Сумма штрафов
    public bool HasOverdue { get; init; }           // Есть ли просрочки
}
