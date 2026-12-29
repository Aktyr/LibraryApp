namespace LibApp.Core.DTO.Settings;

public record PenaltySettingsDTO
{
    public decimal DailyRate { get; init; }
    public decimal? MaxPenalty { get; init; }
    public int GracePeriodDays { get; init; }
}
