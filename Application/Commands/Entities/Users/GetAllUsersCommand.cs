namespace LibApp.Application.Commands.Entities.Users;

/// <summary>
/// Серверная страница пользователей: поиск, фильтры и сортировка выполняются в БД,
/// в память попадает только <see cref="GetUsersRequest.PageSize"/> записей.
/// </summary>
public class GetAllUsersCommand(IUnitOfWork unitOfWork, IConverter<User, UserDTO> userConverter)
    : IGetQuery<GetUsersRequest, UserResponse>, ICommand
{
    private const int MaxPageSize = 200;

    public async Task<UserResponse> Execute(GetUsersRequest request, CancellationToken cancellationToken)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize < 1 ? 20 : Math.Min(request.PageSize, MaxPageSize);

        var userRepo = unitOfWork.GetRepository<User>();

        var filter = BuildFilter(request);
        var orderBy = BuildOrder(request);

        var totalCount = await userRepo.CountAsync(filter, cancellationToken);

        // Include после Skip/Take: EF ограничивает выборку пользователей,
        // а выдачи подтягивает только для текущей страницы.
        var users = await userRepo.GetWithoutTrackingAsync(
            filter: filter,
            orderBy: orderBy,
            skip: (pageNumber - 1) * pageSize,
            take: pageSize,
            cancellationToken: cancellationToken,
            includePaths: [IncludePaths.User.RoomBooks]);

        var dtos = users.Select(userConverter.ToDto).ToArray();

        return new UserResponse(
            "Ok",
            $"Found {dtos.Length} users. Total: {totalCount}.",
            dtos,
            totalCount);
    }

    private static Expression<Func<User, bool>>? BuildFilter(GetUsersRequest request)
    {
        var query = request.Query?.Trim().ToLower();
        var hasQuery = !string.IsNullOrWhiteSpace(query);
        var role = request.Role;
        var status = request.Status;
        var nearestReturn = request.NearestReturn;
        var nearestReturnOp = request.NearestReturnOperator;

        if (!hasQuery && !role.HasValue && !status.HasValue && !nearestReturn.HasValue)
            return null;

        var thresholdDate = nearestReturn.HasValue
            ? DateTime.UtcNow.AddDays(nearestReturn.Value)
            : (DateTime?)null;

        return u =>
            (!hasQuery ||
                u.LastName.ToLower().Contains(query!) ||
                u.FirstName.ToLower().Contains(query!) ||
                u.MiddleName.ToLower().Contains(query!) ||
                u.Email.ToLower().Contains(query!) ||
                u.ContactInfo.ToLower().Contains(query!)) &&
            (!role.HasValue || u.Role == role.Value) &&
            (!status.HasValue || u.SubscriptionStatus == status.Value) &&
            (!nearestReturn.HasValue ||
                (u.RoomBooks.Any(rb => rb.ReturnDate == null && rb.Deadline.HasValue) &&
                 (
                     (nearestReturnOp == ">" || nearestReturnOp == ">=") &&
                     u.RoomBooks.All(rb => rb.ReturnDate != null || !rb.Deadline.HasValue || rb.Deadline > thresholdDate!.Value)
                 ) ||
                 (
                     (nearestReturnOp == "<" || nearestReturnOp == "<=") &&
                     u.RoomBooks.All(rb => rb.ReturnDate != null || !rb.Deadline.HasValue || rb.Deadline < thresholdDate!.Value)
                 ) ||
                 (
                     nearestReturnOp == "=" &&
                     u.RoomBooks.All(rb => rb.ReturnDate != null || !rb.Deadline.HasValue || rb.Deadline == thresholdDate!.Value)
                 ) ||
                 (
                     nearestReturnOp == null &&
                     u.RoomBooks.All(rb => rb.ReturnDate != null || !rb.Deadline.HasValue || rb.Deadline > thresholdDate!.Value)
                 )
                ));
    }

    private static Func<IQueryable<User>, IOrderedQueryable<User>> BuildOrder(GetUsersRequest request)
    {
        var desc = request.SortDescending;

        return request.SortBy?.ToLowerInvariant() switch
        {
            "email" => desc
                ? q => q.OrderByDescending(u => u.Email)
                : q => q.OrderBy(u => u.Email),
            "role" => desc
                ? q => q.OrderByDescending(u => u.Role)
                : q => q.OrderBy(u => u.Role),
            "status" => desc
                ? q => q.OrderByDescending(u => u.SubscriptionStatus)
                : q => q.OrderBy(u => u.SubscriptionStatus),
            "nearestreturn" => desc
                ? q => q.OrderByDescending(u => u.RoomBooks
                    .Where(rb => rb.ReturnDate == null && rb.Deadline.HasValue)
                    .Select(rb => (DateTime?)rb.Deadline).Min())
                    .ThenBy(u => u.LastName).ThenBy(u => u.FirstName)
                : q => q.OrderBy(u => u.RoomBooks
                    .Where(rb => rb.ReturnDate == null && rb.Deadline.HasValue)
                    .Select(rb => (DateTime?)rb.Deadline).Min())
                    .ThenBy(u => u.LastName).ThenBy(u => u.FirstName),
            "activeloans" => desc
                ? q => q.OrderByDescending(u => u.RoomBooks.Count(rb => rb.ReturnDate == null))
                    .ThenBy(u => u.LastName).ThenBy(u => u.FirstName)
                : q => q.OrderBy(u => u.RoomBooks.Count(rb => rb.ReturnDate == null))
                    .ThenBy(u => u.LastName).ThenBy(u => u.FirstName),
            _ => desc
                ? q => q.OrderByDescending(u => u.LastName).ThenByDescending(u => u.FirstName)
                : q => q.OrderBy(u => u.LastName).ThenBy(u => u.FirstName)
        };
    }
}
