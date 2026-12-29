namespace LibApp.Core.DTO.Borrowing;

public record BorrowedBookDTO
{
    public Guid Id { get; init; }
    public Guid BookId { get; init; }
    public string BookTitle { get; init; } = default!;
    public string BookAuthor { get; init; } = default!;
    public string RoomName { get; init; } = default!;
    public DateTime Borrow { get; init; }
    public DateTime? Deadline { get; init; }
    public DateTime? ReturnDate { get; init; }
    public decimal? Penalty { get; init; }
    public int TotalExtendedDays { get; init; }
    public bool IsPenaltyPaid { get; init; }
}
