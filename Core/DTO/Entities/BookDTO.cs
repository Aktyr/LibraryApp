namespace LibApp.Core.DTO.Entities;

public record BookDTO
{
    public Guid Id { get; init; }
    public string Title { get; init; } = default!;
    public string Author { get; init; } = default!;
    public int Year { get; init; }
    public string Publisher { get; init; } = default!;
    public string Genre { get; init; } = default!;
    public ICollection<RoomBookDTO> RoomBook { get; init; } = default!;
    public bool IsDiscarded { get; init; }
    public string Description { get; init; } = "";
    public ICollection<BookImageDTO>? Images { get; init; }

    /// <summary>Удобный доступ к основной обложке для карточек каталога.</summary>
    public string? MainCoverUrl => Images?.FirstOrDefault(i => i.IsMain)?.Url
                                   ?? Images?.FirstOrDefault()?.Url;
}
