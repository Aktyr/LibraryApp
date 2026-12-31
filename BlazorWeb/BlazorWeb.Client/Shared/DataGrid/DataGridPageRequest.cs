using System.Collections.Generic;

namespace BlazorWeb.Components.Shared.DataGrid;

/// <summary>
/// Параметры запроса серверной страницы: номер, размер, сортировка и фильтры.
/// Формируется DataGrid, применяется страницей-владельцем.
/// </summary>
/// <param name="PageNumber">Запрошенная страница, начиная с 1.</param>
/// <param name="PageSize">Количество строк на странице.</param>
/// <param name="SortColumn">
/// Значение <see cref="DataGridColumn{TItem}.ServerSortKey"/> выбранной колонки
/// или <c>null</c>, если сортировка не задана.
/// </param>
/// <param name="SortDescending">Направление сортировки.</param>
/// <param name="Filters">Активные чип-фильтры текущей страницы.</param>
public sealed record DataGridPageRequest(
    int PageNumber,
    int PageSize,
    string? SortColumn,
    bool SortDescending,
    IReadOnlyList<FilterClause> Filters);
