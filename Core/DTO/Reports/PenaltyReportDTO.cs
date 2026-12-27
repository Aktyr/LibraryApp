using LibApp.Core.Enums;

namespace LibApp.Core.DTO.Reports;

/// <summary>Строка отчёта «Штрафы»: начисленный штраф по выдаче и статус оплаты.</summary>
public record PenaltyReportDTO(
    Guid UserRoomBookId,
    Guid UserId,
    string UserFullName,
    bool IsUserDeleted,
    string BookTitle,
    string BookAuthor,
    string RoomName,
    DateTime BorrowDate,
    DateTime? Deadline,
    decimal Penalty,
    PenaltyPaymentStatus PaymentStatus,
    DateTime? PaidAt,
    string? PaidBy);