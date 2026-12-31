namespace LibApp.Application.Commands.Audit;

/// <summary>
/// Серверная страница журнала аудита: фильтры, поиск и сортировка выполняются в БД.
/// </summary>
public class GetAuditLogCommand(IUnitOfWork unitOfWork)
    : IGetQuery<GetAuditLogRequest, AuditLogResponse>, ICommand
{
    private const int MaxPageSize = 200;

    public async Task<AuditLogResponse> Execute(GetAuditLogRequest request, CancellationToken ct)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize < 1 ? 50 : Math.Min(request.PageSize, MaxPageSize);

        var repo = unitOfWork.GetRepository<AuditLog>();

        var from = request.FromDate.HasValue
            ? DateTime.SpecifyKind(request.FromDate.Value, DateTimeKind.Utc)
            : (DateTime?)null;

        // Если передана только дата (время 00:00:00), добавляем день,
        // чтобы включить все записи за "ToDate"
        var to = request.ToDate.HasValue
            ? DateTime.SpecifyKind(request.ToDate.Value, DateTimeKind.Utc).AddDays(1).AddTicks(-1)
            : (DateTime?)null;

        // GroupBy(1).Select(Count()) — SQL COUNT(*) без материализации строк.
        var countResult = await repo.ExecuteQueryAsync(
            query => ApplyFilters(query, request, from, to).GroupBy(l => 1).Select(g => g.Count()), ct);
        var totalCount = countResult.FirstOrDefault();

        var raw = await repo.ExecuteQueryAsync(query =>
        {
            query = ApplyFilters(query, request, from, to);
            query = ApplySort(query, request);

            return query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(l => new
                {
                    Id = l.Id,
                    l.Timestamp,
                    l.UserId,
                    l.UserName,
                    l.ActionType,
                    l.EntityType,
                    l.EntityId,
                    l.Details
                });
        }, ct);

        var dtos = raw.Select(x => new AuditLogDTO
        {
            Id = x.Id.Value,
            Timestamp = x.Timestamp,
            UserId = x.UserId?.Value,
            UserName = x.UserName,
            ActionType = x.ActionType,
            EntityType = x.EntityType,
            EntityId = x.EntityId,
            Details = x.Details
        }).ToArray();

        return ResponseFactory.List<AuditLog, AuditLogDTO, AuditLogResponse>(
            dtos, totalCount);
    }

    private static IQueryable<AuditLog> ApplyFilters(
        IQueryable<AuditLog> query, GetAuditLogRequest request, DateTime? from, DateTime? to)
    {
        if (from.HasValue)
            query = query.Where(l => l.Timestamp >= from.Value);

        if (to.HasValue)
            query = query.Where(l => l.Timestamp <= to.Value);

        if (request.ActionType.HasValue)
            query = query.Where(l => l.ActionType == request.ActionType.Value);

        if (request.UserId.HasValue)
        {
            var id = new Id(request.UserId.Value);
            query = query.Where(l => l.UserId == id);
        }

        if (!string.IsNullOrWhiteSpace(request.EntityType))
            query = query.Where(l => l.EntityType == request.EntityType);

        if (request.EntityId.HasValue)
        {
            var id = request.EntityId.Value;
            query = query.Where(l => l.EntityId == id);
        }

        if (!string.IsNullOrWhiteSpace(request.DetailsFilter))
        {
            var df = request.DetailsFilter.Trim().ToLower();
            query = query.Where(l => l.Details != null && l.Details.ToLower().Contains(df));
        }

        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var q = request.Query.Trim().ToLower();
            query = query.Where(l =>
                l.UserName.ToLower().Contains(q) ||
                l.EntityType.ToLower().Contains(q) ||
                (l.Details != null && l.Details.ToLower().Contains(q)));
        }

        return query;
    }

    private static IQueryable<AuditLog> ApplySort(IQueryable<AuditLog> query, GetAuditLogRequest request)
    {
        var desc = request.SortDescending;

        return request.SortBy?.ToLowerInvariant() switch
        {
            "user" => desc
                ? query.OrderByDescending(l => l.UserName).ThenByDescending(l => l.Id)
                : query.OrderBy(l => l.UserName).ThenBy(l => l.Id),
            "action" => desc
                ? query.OrderByDescending(l => l.ActionType).ThenByDescending(l => l.Id)
                : query.OrderBy(l => l.ActionType).ThenBy(l => l.Id),
            "entity" => desc
                ? query.OrderByDescending(l => l.EntityType).ThenByDescending(l => l.Id)
                : query.OrderBy(l => l.EntityType).ThenBy(l => l.Id),
            "entityid" => desc
                ? query.OrderByDescending(l => l.EntityId).ThenByDescending(l => l.Id)
                : query.OrderBy(l => l.EntityId).ThenBy(l => l.Id),
            "details" => desc
                ? query.OrderByDescending(l => l.Details).ThenByDescending(l => l.Id)
                : query.OrderBy(l => l.Details).ThenBy(l => l.Id),
            // По умолчанию — свежие записи сверху. Id стабилизирует страницы при совпадении времени.
            "timestamp" when desc => query.OrderByDescending(l => l.Timestamp).ThenByDescending(l => l.Id),
            "timestamp" => query.OrderBy(l => l.Timestamp).ThenBy(l => l.Id),
            _ => query.OrderByDescending(l => l.Timestamp).ThenByDescending(l => l.Id)
        };
    }
}
