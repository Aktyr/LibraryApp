namespace LibApp.Core.Responses.Reports;

public record PenaltiesReportResponse(
    string Status,
    string Message,
    PenaltyReportDTO[] Data) : IGetResponse;