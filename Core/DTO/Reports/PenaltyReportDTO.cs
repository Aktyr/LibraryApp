using LibApp.Core.Enums;

namespace LibApp.Core.DTO.Reports;

/// <summary>Строка отчёта «Штрафы»: начисленный штраф по выдаче и статус оплаты.</summary>
public record PenaltyReportDTO
{
    public Guid UserRoomBookId { get; init; }
    public Guid UserId { get; init; }
    public string UserFullName { get; init; } = default!;
    public bool IsUserDeleted { get; init; }
    public string BookTitle { get; init; } = default!;
    public string BookAuthor { get; init; } = default!;
    public string RoomName { get; init; } = default!;
    public DateTime BorrowDate { get; init; }
    public DateTime? Deadline { get; init; }
    public decimal Penalty { get; init; }
    public PenaltyPaymentStatus PaymentStatus { get; init; }
    public DateTime? PaidAt { get; init; }
    public string? PaidBy { get; init; }
}
