namespace LibApp.Core.DTO.Entities;

public record BookImageDTO
{
    public Guid Id { get; init; }
    public Guid BookId { get; init; }
    public string Url { get; init; } = default!;
    public int SortOrder { get; init; }
    public bool IsMain { get; init; }
}
