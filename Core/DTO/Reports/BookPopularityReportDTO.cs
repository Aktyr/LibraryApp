namespace LibApp.Core.DTO.Reports;

public record BookPopularityReportDTO
{
    public Guid BookId { get; init; }
    public string Title { get; init; } = default!;
    public string Author { get; init; } = default!;
    public int TotalBorrowedCount { get; init; }
    public int CurrentBorrowedCount { get; init; }
}
