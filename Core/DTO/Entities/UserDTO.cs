namespace LibApp.Core.DTO.Entities;

public record UserDTO
{
    public Guid Id { get; init; }
    public string LastName { get; init; } = default!;
    public string FirstName { get; init; } = default!;
    public string MiddleName { get; init; } = default!;
    public string ContactInfo { get; init; } = default!;
    public TimeSpan? NearestReturnTimeSpan { get; init; }
    public ICollection<UserRoomBookDTO> RoomBooks { get; init; } = default!;
    public UserRole Role { get; init; } = UserRole.Reader;
    public int ActiveBorrowedCount { get; init; }
    public string Email { get; init; } = "";
    public SubscriptionStatus SubscriptionStatus { get; init; } = SubscriptionStatus.Active;
    public bool IsDeleted { get; init; }
}
