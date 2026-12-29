namespace LibApp.Core.DTO.Entities;

public record DiscardedBookDTO
{
    public Guid Id { get; init; }
    public Guid BookId { get; init; }
    public string BookTitle { get; init; } = default!;
    public Guid RoomId { get; init; }
    public string RoomName { get; init; } = default!;
    public int Amount { get; init; }
    public DateTime DiscardedDate { get; init; }
    public DiscardReason DiscardReason { get; init; }
    public string? ApprovedBy { get; init; }
    public decimal? CompensationAmount { get; init; }
    public bool CompensationIsPaid { get; init; } = false;
    public DateTime? CompensationPaidAt { get; init; }
    public Guid? ReaderId { get; init; }
    public string? ReaderName { get; init; }
}
