namespace LibApp.Core.DTO.Borrowing;

public record BorrowRequestDTO
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public string UserFullName { get; init; } = default!;
    public Guid RoomBookId { get; init; }
    public string BookTitle { get; init; } = default!;
    public string BookAuthor { get; init; } = default!;
    public string RoomName { get; init; } = default!;
    public BorrowRequestStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ProcessedAt { get; init; }
    public Guid? ProcessedByUserId { get; init; }
    public string? ProcessedByFullName { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public DateTime? PickedUpAt { get; init; }
    public string? Comment { get; init; }
}
