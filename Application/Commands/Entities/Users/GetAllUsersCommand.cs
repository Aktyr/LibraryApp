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

        // Пороговая дата вычисляется один раз вне лямбды-выражения.
        var thresholdDate = nearestReturn.HasValue
            ? DateTime.UtcNow.AddDays(nearestReturn.Value)
            : (DateTime?)null;

        return u =>
            // Текстовый поиск по ФИО, email и контактной информации
            (!hasQuery ||
                u.LastName.ToLower().Contains(query!) ||
                u.FirstName.ToLower().Contains(query!) ||
                u.MiddleName.ToLower().Contains(query!) ||
                u.Email.ToLower().Contains(query!) ||
                u.ContactInfo.ToLower().Contains(query!)) &&

            // Фильтр по роли
            (!role.HasValue || u.Role == role.Value) &&

            // Фильтр по статусу подписки
            (!status.HasValue || u.SubscriptionStatus == status.Value) &&

            // Фильтр по ближайшему возврату: у пользователя должна быть
            // хотя бы одна активная выдача с дедлайном, и все такие дедлайны
            // должны удовлетворять выбранному оператору сравнения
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
            "email" => OrderBy(u => u.Email, desc),
            "role" => OrderBy(u => u.Role, desc),
            "status" => OrderBy(u => u.SubscriptionStatus, desc),
            "nearestreturn" => OrderBy(
                u => u.RoomBooks
                    .Where(rb => rb.ReturnDate == null && rb.Deadline.HasValue)
                    .Select(rb => (DateTime?)rb.Deadline)
                    .Min(), desc),
            "activeloans" => OrderBy(
                u => u.RoomBooks.Count(rb => rb.ReturnDate == null), desc),
            _ => OrderBy(u => u.LastName, desc),
        };

        /// <summary>Сортировка по ключу с досортировкой по фамилии и имени.</summary>
        static Func<IQueryable<User>, IOrderedQueryable<User>> OrderBy<TKey>(
            Expression<Func<User, TKey>> keySelector, bool descending)
        {
            return descending
                ? q => q.OrderByDescending(keySelector).ThenBy(u => u.LastName).ThenBy(u => u.FirstName)
                : q => q.OrderBy(keySelector).ThenBy(u => u.LastName).ThenBy(u => u.FirstName);
        }
    }
}
