using LibApp.Core.Responses.Reports;

namespace LibApp.Application.Commands.Reports;

/// <summary>
/// Отчёт «Активность пользователей»: серверная пагинация и сортировка,
/// в память попадает только страница с агрегированными счётчиками.
/// </summary>
public class GetUserActivityReportCommand(IUnitOfWork unitOfWork)
    : IGetQuery<GetUserActivityRequest, UserActivityReportResponse>, ICommand
{
    private const int MaxPageSize = 200;

    public async Task<UserActivityReportResponse> Execute(GetUserActivityRequest request, CancellationToken ct)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize < 1 ? 20 : Math.Min(request.PageSize, MaxPageSize);

        var repo = unitOfWork.GetRepository<User>();

        // Границы периода: дата приходит без времени, поэтому ToDate расширяем до конца суток.
        // Kind приводим к Utc — BorrowDate хранится в UTC (см. DateTimeToUtcConverter).
        var from = request.FromDate.HasValue
            ? DateTime.SpecifyKind(request.FromDate.Value, DateTimeKind.Utc)
            : DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);

        var to = request.ToDate.HasValue
            ? DateTime.SpecifyKind(request.ToDate.Value, DateTimeKind.Utc).AddDays(1).AddTicks(-1)
            : DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);

        var hasPeriod = request.FromDate.HasValue || request.ToDate.HasValue;

        // Загружаем пользователей с выдачами для агрегации в памяти
        var users = await repo.GetWithoutTrackingAsync(
            cancellationToken: ct,
            includePaths: [IncludePaths.User.RoomBooks]);

        // Фильтрация по периоду и статусу
        var filtered = users.Where(u =>
        {
            var inPeriod = !hasPeriod || u.RoomBooks.Any(urb =>
                urb.BorrowDate >= from && urb.BorrowDate <= to);

            if (!inPeriod) return false;

            if (request.OnlyWithOverdue)
            {
                if (!u.RoomBooks.Any(urb =>
                    urb.BorrowDate >= from && urb.BorrowDate <= to &&
                    urb.ReturnDate == null && urb.Deadline.HasValue && urb.Deadline < DateTime.UtcNow))
                    return false;
            }

            if (request.OnlyActive)
            {
                if (!u.RoomBooks.Any(urb =>
                    urb.BorrowDate >= from && urb.BorrowDate <= to && urb.ReturnDate == null))
                    return false;
            }

            return true;
        });

        var totalCount = filtered.Count();

        // Агрегация и пагинация
        var rawData = filtered
            .OrderByDescending(u => u.RoomBooks
                .Where(urb => urb.BorrowDate >= from && urb.BorrowDate <= to)
                .Sum(urb => (decimal?)urb.Penalty) ?? 0)
            .Select(u => new
            {
                Id = u.Id,
                u.LastName,
                u.FirstName,
                u.MiddleName,
                u.Email,
                TotalBorrowedCount = u.RoomBooks.Count(urb =>
                    urb.BorrowDate >= from && urb.BorrowDate <= to),
                CurrentBorrowedCount = u.RoomBooks.Count(urb =>
                    urb.BorrowDate >= from && urb.BorrowDate <= to && urb.ReturnDate == null),
                TotalPenalty = u.RoomBooks
                    .Where(urb => urb.BorrowDate >= from && urb.BorrowDate <= to)
                    .Sum(urb => (decimal?)urb.Penalty) ?? 0,
                HasOverdue = u.RoomBooks.Any(urb =>
                    urb.BorrowDate >= from && urb.BorrowDate <= to &&
                    urb.ReturnDate == null && urb.Deadline.HasValue && urb.Deadline < DateTime.UtcNow)
            })
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        // Досортировка в памяти: при равных штрафах строки не должны «прыгать» между запросами.
        var dtos = rawData
            .OrderByDescending(x => x.TotalPenalty)
            .ThenByDescending(x => x.TotalBorrowedCount)
            .ThenBy(x => x.LastName, StringComparer.CurrentCulture)
            .ThenBy(x => x.FirstName, StringComparer.CurrentCulture)
            .Select(x => new UserActivityReportDTO
            {
                UserId = x.Id.Value,
                FullName = $"{x.LastName} {x.FirstName} {x.MiddleName}".Trim(),
                Email = x.Email,
                TotalBorrowedCount = x.TotalBorrowedCount,
                CurrentBorrowedCount = x.CurrentBorrowedCount,
                TotalPenalty = x.TotalPenalty,
                HasOverdue = x.HasOverdue
            })
            .ToArray();

        return ResponseFactory.Found<User, UserActivityReportDTO, UserActivityReportResponse>(dtos, totalCount);
    }
}