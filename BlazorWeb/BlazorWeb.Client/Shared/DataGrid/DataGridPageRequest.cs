namespace BlazorWeb.Components.Shared.DataGrid;

/// <summary>
/// Параметры запроса серверной страницы: номер, размер и сортировка.
/// Формируется DataGrid, применяется страницей-владельцем.
/// </summary>
/// <param name="PageNumber">Запрошенная страница, начиная с 1.</param>
/// <param name="PageSize">Количество строк на странице.</param>
/// <param name="SortColumn">
/// Значение <see cref="DataGridColumn{TItem}.ServerSortKey"/> выбранной колонки
/// или <c>null</c>, если сортировка не задана.
/// </param>
/// <param name="SortDescending">Направление сортировки.</param>
public sealed record DataGridPageRequest(
    int PageNumber,
    int PageSize,
    string? SortColumn,
    bool SortDescending);
