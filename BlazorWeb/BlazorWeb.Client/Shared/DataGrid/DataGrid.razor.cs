using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using BlazorWeb.Client.Resources;
using LibApp.Core.Resources;

namespace BlazorWeb.Components.Shared.DataGrid;

public partial class DataGrid<TItem> : IAsyncDisposable
{
    #region Параметры
    [Inject] public NavigationManager NavManager { get; set; } = default!;
    [Inject] public IStringLocalizer<BlazorWeb.Client.Resources.SharedResources> L { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyList<TItem> Items { get; set; } = Array.Empty<TItem>();
    [Parameter, EditorRequired] public IReadOnlyList<DataGridColumn<TItem>> Columns { get; set; } = Array.Empty<DataGridColumn<TItem>>();
    [Parameter] public IReadOnlyList<DataGridAction<TItem>> Actions { get; set; } = Array.Empty<DataGridAction<TItem>>();
    [Parameter] public DataGridSelectionMode SelectionMode { get; set; } = DataGridSelectionMode.Multiple;
    [Parameter] public EventCallback<IReadOnlyList<TItem>> SelectionChanged { get; set; }

    [Parameter] public bool ShowFilter { get; set; } = true;
    [Parameter] public bool NoWrap { get; set; } = true;
    [Parameter] public string? FilterPlaceholder { get; set; }
    [Parameter] public Func<TItem, string, bool>? FilterPredicate { get; set; }
    [Parameter] public bool IsLoading { get; set; } = false;


    /// <summary>Включает режим серверного поиска (отключает локальную фильтрацию).</summary>
    [Parameter] public bool IsServerSideSearch { get; set; } = false;

    /// <summary>
    /// Режим серверной пагинации: <see cref="Items"/> содержит только текущую страницу,
    /// общее число строк задаёт <see cref="TotalCount"/>, а за страницами грид ходит
    /// через <see cref="OnPageRequest"/>.
    /// </summary>
    [Parameter] public bool IsServerSidePaging { get; set; } = false;

    /// <summary>Общее число строк на сервере (только для режима серверной пагинации).</summary>
    [Parameter] public int TotalCount { get; set; } = 0;

    /// <summary>
    /// Запрос очередной страницы при серверной пагинации. Страница-владелец
    /// загружает данные и обновляет <see cref="Items"/> и <see cref="TotalCount"/>.
    /// </summary>
    [Parameter] public EventCallback<DataGridPageRequest> OnPageRequest { get; set; }

    /// <summary>Событие, вызываемое при вводе текста в поиск (для серверного поиска).</summary>
    [Parameter] public EventCallback<string> OnSearch { get; set; }

    /// <summary>Событие изменения набора чип-фильтров: добавление, изменение, удаление или очистка.</summary>
    [Parameter] public EventCallback<IReadOnlyList<FilterClause>> OnFiltersChanged { get; set; }


    [Parameter] public bool ShowStatus { get; set; } = false;
    [Parameter] public string? StatusMessage { get; set; }
    [Parameter] public bool ShowSelectionInfo { get; set; } = true;
    [Parameter] public bool ShowClearSelection { get; set; } = true;
    [Parameter] public bool ShowResetSort { get; set; } = true;
    [Parameter] public bool ShowResetColumnWidths { get; set; } = true;
    [Parameter] public bool ShowExport { get; set; } = true;
    [Parameter] public string ExportFileName { get; set; } = "export";

    /// <summary>Подсказка по работе с таблицей; null — стандартный текст из ресурсов.</summary>
    [Parameter]
    public string? Hint { get; set; }
    [Parameter] public EventCallback<TItem> OnRowDoubleClick { get; set; }
    [Parameter] public EventCallback<TItem> OnRowClick { get; set; }

    [Parameter] public int PageSize { get; set; } = 50;
    [Parameter] public bool ShowPagination { get; set; } = true;
    [Parameter] public bool ShowPageSizeSelector { get; set; } = true;
    [Parameter] public int[] PageSizeOptions { get; set; } = { 10, 25, 50, 100, 200 };

    #endregion

    #region Состояние

    private ElementReference tableRef;
    private ElementReference _headerCheckbox;
    private IJSObjectReference? resizeModule;
    private DotNetObjectReference<DataGrid<TItem>>? selfRef;

    private readonly List<TItem> filteredItems = new();
    private readonly List<TItem> _selected = new();
    private readonly Dictionary<string, double> _columnWidths = new();

    private TItem lastSelected = default!;
    private bool hasLastSelected;

    private string filter = "";
    private readonly List<(string ColId, bool Ascending)> sortCriteria = new();

    private bool contextMenuVisible;
    private double contextMenuX;
    private double contextMenuY;

    // Текущий размер страницы. Параметр PageSize задаёт значение по умолчанию,
    // а выбор пользователя (селектор или localStorage) хранится здесь, чтобы
    // перерисовка родителя не сбрасывала его обратно к параметру.
    private int _pageSize;
    private int _lastPageSize;

    private readonly List<FilterClause> filterClauses = new();
    private bool filterMenuVisible;
    private FilterClause editingClause = new();
    private int editingIndex = -1;

    private IReadOnlyList<DataGridAction<TItem>> toolbarActions = Array.Empty<DataGridAction<TItem>>();
    private IReadOnlyList<DataGridAction<TItem>> contextMenuActions = Array.Empty<DataGridAction<TItem>>();

    private bool operatorMenuOpen;
    private bool hintOpen;
    private bool settingsMenuOpen;
    private bool exportMenuOpen;

    public IReadOnlyList<TItem> SelectedItems => _selected;

    #endregion

    #region Жизненный цикл

    protected override void OnParametersSet()
    {
        toolbarActions = Actions.Where(a => a.ShowInToolbar).ToList();
        contextMenuActions = Actions.Where(a => a.ShowInContextMenu).ToList();

        if (_pageSize == 0 || PageSize != _lastPageSize)
        {
            _pageSize = PageSize;
            currentPage = 1;
            _lastPageSize = PageSize;
        }
        RefreshFiltered();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try
            {
                selfRef = DotNetObjectReference.Create(this);
                resizeModule = await JS.InvokeAsync<IJSObjectReference>("import", "./Shared/DataGrid/DataGrid.razor.js");
                var minWidths = Columns.Select(c => c.MinWidth).ToArray();
                await resizeModule.InvokeVoidAsync("initColumnResize", tableRef, selfRef, minWidths);

                // Загрузка PageSize из localStorage. localStorage отдаёт строку,
                // поэтому читаем её как string и разбираем сами.
                var savedRaw = await JS.InvokeAsync<string?>("localStorage.getItem", "dataGrid_pageSize");
                if (int.TryParse(savedRaw, out var savedSize)
                    && PageSizeOptions.Contains(savedSize)
                    && savedSize != _pageSize)
                {
                    _pageSize = savedSize;
                    currentPage = 1;

                    if (IsServerSidePaging)
                    {
                        currentPage = 1;
                        await RequestPageAsync();
                    }
                    else
                    {
                        RefreshFiltered();
                    }

                    StateHasChanged();
                }
            }
            catch (Exception ex) { Console.WriteLine($"[DataGrid] JS init failed: {ex.Message}"); }
        }

        // Обновление indeterminate состояния чекбокса
        try
        {
            if (resizeModule != null)
                await resizeModule.InvokeVoidAsync("setCheckboxIndeterminate", _headerCheckbox, IsAnySelected && !IsAllSelected);
        }
        catch { }
    }

    public async ValueTask DisposeAsync()
    {
        try { if (resizeModule is not null) await resizeModule.DisposeAsync(); } catch (JSDisconnectedException) { }
        selfRef?.Dispose();
    }

    #endregion

    #region Ширины колонок

    private double WidthFor(DataGridColumn<TItem> col) => _columnWidths.TryGetValue(col.Id, out var w) ? w : col.Width;
    private void ResetColumnWidths() { _columnWidths.Clear(); settingsMenuOpen = false; StateHasChanged(); }

    [JSInvokable]
    public Task OnColumnResizeEnd(int colIndex, double width)
    {
        if (colIndex < 0 || colIndex >= Columns.Count) return Task.CompletedTask;
        var col = Columns[colIndex];
        _columnWidths[col.Id] = Math.Max(col.MinWidth, width);
        StateHasChanged();
        return Task.CompletedTask;
    }

    #endregion

    #region Фильтрация и сортировка

    private void RefreshFiltered()
    {
        // Серверная пагинация: Items — уже готовая страница. Фильтрация, сортировка
        // и срез строк выполняются в БД, локально их повторять нельзя.
        if (IsServerSidePaging)
        {
            filteredItems.Clear();
            filteredItems.AddRange(Items);
            if (currentPage > TotalPages) currentPage = TotalPages;
            if (currentPage < 1) currentPage = 1;
            pageItems.Clear();
            pageItems.AddRange(Items);
            return;
        }

        IEnumerable<TItem> result = Items;

        // Если это серверный поиск — мы доверяем родителю, он уже прислал отфильтрованные данные
        if (!IsServerSideSearch)
        {
            if (!string.IsNullOrWhiteSpace(filter) || filterClauses.Count > 0)
                result = result.Where(MatchesFilter);
        }

        result = ApplySort(result);
        filteredItems.Clear();
        filteredItems.AddRange(result);
        if (currentPage > TotalPages) currentPage = TotalPages;
        if (currentPage < 1) currentPage = 1;
        RebuildPage();
    }

    private bool MatchesFilter(TItem item)
    {
        if (FilterPredicate is not null && !string.IsNullOrWhiteSpace(filter))
        {
            if (!FilterPredicate(item, filter)) return false;
        }
        else if (!string.IsNullOrWhiteSpace(filter) && !TextSearchMatches(item)) return false;

        foreach (var clause in filterClauses)
            if (!EvalClause(item, clause)) return false;

        return true;
    }

    private bool TextSearchMatches(TItem item)
    {
        foreach (var col in Columns)
        {
            var text = col.FilterText?.Invoke(item) ?? col.Value?.Invoke(item)?.ToString();
            if (!string.IsNullOrEmpty(text) && text.Contains(filter, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private bool EvalClause(TItem item, FilterClause c)
    {
        var col = Columns.FirstOrDefault(x => x.Id == c.ColumnId
                                          || x.ServerSortKey == c.ColumnId);
        if (col is null) return true;

        object? raw = col.Value?.Invoke(item);
        string text = col.FilterText?.Invoke(item) ?? raw?.ToString() ?? "";
        // Даты сравниваем по локальному дню из FilterText: Value хранит UTC-инстант,
        // и строка, видимая как 25.11, иначе не попадёт в фильтр «= 25.11».
        object? comparable = col.FilterKind == FilterKind.Date ? LocalDay(raw, text) : raw;

        // Специальная обработка для Enum: сравниваем по строковому имени значения
        if (col.FilterKind == FilterKind.Enum && raw != null)
        {
            var enumStr = raw.ToString() ?? "";
            return c.Operator switch
            {
                FilterOperator.Equals => string.Equals(enumStr, c.Value, StringComparison.OrdinalIgnoreCase),
                FilterOperator.NotEquals => !string.Equals(enumStr, c.Value, StringComparison.OrdinalIgnoreCase),
                FilterOperator.In => SplitList(c.Value).Any(v => string.Equals(enumStr, v, StringComparison.OrdinalIgnoreCase)),
                FilterOperator.NotIn => !SplitList(c.Value).Any(v => string.Equals(enumStr, v, StringComparison.OrdinalIgnoreCase)),
                FilterOperator.IsEmpty => string.IsNullOrWhiteSpace(enumStr),
                FilterOperator.IsNotEmpty => !string.IsNullOrWhiteSpace(enumStr),
                _ => text.Contains(c.Value ?? "", StringComparison.OrdinalIgnoreCase)
            };
        }

        return c.Operator switch
        {
            FilterOperator.Contains => text.Contains(c.Value ?? "", StringComparison.OrdinalIgnoreCase),
            FilterOperator.NotContains => !text.Contains(c.Value ?? "", StringComparison.OrdinalIgnoreCase),
            FilterOperator.StartsWith => text.StartsWith(c.Value ?? "", StringComparison.OrdinalIgnoreCase),
            FilterOperator.NotStartsWith => !text.StartsWith(c.Value ?? "", StringComparison.OrdinalIgnoreCase),
            FilterOperator.EndsWith => text.EndsWith(c.Value ?? "", StringComparison.OrdinalIgnoreCase),
            FilterOperator.NotEndsWith => !text.EndsWith(c.Value ?? "", StringComparison.OrdinalIgnoreCase),
            FilterOperator.In => SplitList(c.Value).Any(v => string.Equals(text, v, StringComparison.OrdinalIgnoreCase)),
            FilterOperator.NotIn => !SplitList(c.Value).Any(v => string.Equals(text, v, StringComparison.OrdinalIgnoreCase)),
            FilterOperator.Equals => Compare(comparable, c.Value, col.FilterKind) == 0,
            FilterOperator.NotEquals => Compare(comparable, c.Value, col.FilterKind) != 0,
            FilterOperator.Greater => Compare(comparable, c.Value, col.FilterKind) > 0,
            FilterOperator.GreaterOrEqual => Compare(comparable, c.Value, col.FilterKind) >= 0,
            FilterOperator.Less => Compare(comparable, c.Value, col.FilterKind) < 0,
            FilterOperator.LessOrEqual => Compare(comparable, c.Value, col.FilterKind) <= 0,
            FilterOperator.Between => comparable is not null
                && Compare(comparable, c.Value, col.FilterKind) >= 0
                && Compare(comparable, c.Value2, col.FilterKind) <= 0,
            FilterOperator.IsEmpty => string.IsNullOrWhiteSpace(text),
            FilterOperator.IsNotEmpty => !string.IsNullOrWhiteSpace(text),
            FilterOperator.IsTrue => raw is bool tb && tb,
            FilterOperator.IsFalse => raw is bool fb && !fb,
            _ => true
        };
    }

    private static IEnumerable<string> SplitList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<string>();
        return raw.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0);
    }

    private static int Compare(object? a, string? b, FilterKind kind)
    {
        if (a is null || string.IsNullOrEmpty(b)) return 0;
        try
        {
            switch (kind)
            {
                case FilterKind.Number:
                    if (double.TryParse(b, NumberStyles.Any, CultureInfo.InvariantCulture, out var nd))
                        return Convert.ToDouble(a, CultureInfo.InvariantCulture).CompareTo(nd);
                    break;
                case FilterKind.Date:
                    if (DateTime.TryParse(b, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                        return Convert.ToDateTime(a, CultureInfo.InvariantCulture).CompareTo(dt);
                    break;
                case FilterKind.Bool:
                    if (bool.TryParse(b, out var bv)) return Convert.ToBoolean(a).CompareTo(bv);
                    break;
            }
        }
        catch { }
        return string.Compare(a.ToString(), b, StringComparison.OrdinalIgnoreCase);
    }

    private static DateTime? LocalDay(object? raw, string text)
    {
        // FilterText для дат задан как yyyy-MM-dd в локальном дне. Если колонка его не задала,
        // берём Value с переводом зоны: сравнение с датой из datepicker должно совпадать по дню.
        if (DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            return day;
        return raw is DateTime dt ? dt.ToLocalTime().Date : null;
    }

    private IEnumerable<TItem> ApplySort(IEnumerable<TItem> source)
    {
        IOrderedEnumerable<TItem>? ordered = null;
        foreach (var (colId, asc) in sortCriteria)
        {
            var col = Columns.FirstOrDefault(c => c.Id == colId);
            var key = col?.SortKey ?? col?.Value;
            if (key is null) continue;
            ordered = ordered is null
                ? (asc ? source.OrderBy(key) : source.OrderByDescending(key))
                : (asc ? ordered.ThenBy(key) : ordered.ThenByDescending(key));
        }
        return ordered ?? source;
    }

    private async Task SortBy(DataGridColumn<TItem> col)
    {
        // В серверном режиме сортировать можно только колонки с полем на сервере.
        if (IsServerSidePaging && string.IsNullOrEmpty(col.ServerSortKey)) return;

        var idx = sortCriteria.FindIndex(s => s.ColId == col.Id);
        if (idx < 0) sortCriteria.Add((col.Id, true));
        else if (sortCriteria[idx].Ascending) sortCriteria[idx] = (col.Id, false);
        else sortCriteria.RemoveAt(idx);

        currentPage = 1;

        if (IsServerSidePaging) await RequestPageAsync();
        else
        {
            RefreshFiltered();
            StateHasChanged();
        }
    }

    private async Task ResetSort()
    {
        sortCriteria.Clear();
        currentPage = 1;
        settingsMenuOpen = false;

        if (IsServerSidePaging) await RequestPageAsync();
        else RefreshFiltered();
    }

    private string SortIcon(DataGridColumn<TItem> col)
    {
        var idx = sortCriteria.FindIndex(s => s.ColId == col.Id);
        if (idx < 0) return "";
        var arrow = sortCriteria[idx].Ascending ? "▲" : "▼";
        return sortCriteria.Count == 1 ? arrow : $"{arrow}{idx + 1}";
    }

    private async Task OnFilterChanged(ChangeEventArgs e)
    {
        filter = e.Value?.ToString() ?? "";
        currentPage = 1;

        if (IsServerSideSearch || IsServerSidePaging)
        {
            await OnSearch.InvokeAsync(filter);
        }
        else
        {
            RefreshFiltered();
        }
    }
    private async Task ClearFilter()
    {
        filter = "";
        currentPage = 1;

        if (IsServerSideSearch || IsServerSidePaging)
        {
            await OnSearch.InvokeAsync(filter);
        }
        else
        {
            RefreshFiltered();
        }
        StateHasChanged();
    }

    #endregion

    #region Выделение

    private bool IsSelected(TItem item) => _selected.Contains(item);

    // Галочка горит, только если выбраны все элементы на текущей странице
    private bool IsAllSelected => pageItems.Count > 0 && pageItems.All(i => _selected.Contains(i));

    // Неопределенное состояние (если выбрана хотя бы часть на текущей странице)
    private bool IsAnySelected => pageItems.Any(i => _selected.Contains(i));

    private async Task NotifySelectionChangedAsync() => await SelectionChanged.InvokeAsync(_selected.ToList());

    private async Task OnHeaderCheckboxClick(MouseEventArgs e)
    {
        if (e.ShiftKey)
        {
            // Shift+Click по заголовку = выбрать ВСЁ (даже то, что не на странице)
            if (IsAllSelected && _selected.Count == filteredItems.Count)
                _selected.Clear();
            else
            {
                _selected.Clear();
                _selected.AddRange(filteredItems);
            }
        }
        else
        {
            // Обычный клик = выбрать/снять только текущую страницу
            if (IsAllSelected)
            {
                foreach (var p in pageItems) _selected.Remove(p);
            }
            else
            {
                foreach (var p in pageItems) if (!_selected.Contains(p)) _selected.Add(p);
            }
        }
        await NotifySelectionChangedAsync();
        StateHasChanged(); // Принудительно обновляем UI
    }

    private async Task ToggleItemWithShift(TItem item, MouseEventArgs e)
    {
        if (e.ShiftKey && hasLastSelected)
        {
            var lastIndex = filteredItems.IndexOf(lastSelected);
            var currentIndex = filteredItems.IndexOf(item);
            if (lastIndex >= 0 && currentIndex >= 0)
            {
                var start = Math.Min(lastIndex, currentIndex);
                var end = Math.Max(lastIndex, currentIndex);
                for (int i = start; i <= end; i++)
                {
                    if (!_selected.Contains(filteredItems[i])) _selected.Add(filteredItems[i]);
                }
                await NotifySelectionChangedAsync();
                return;
            }
        }

        if (!_selected.Remove(item)) _selected.Add(item);
        lastSelected = item;
        hasLastSelected = true;
        await NotifySelectionChangedAsync();
    }

    private async Task ClearSelection()
    {
        _selected.Clear();
        lastSelected = default!;
        hasLastSelected = false;
        CloseContextMenu();
        await NotifySelectionChangedAsync();
    }

    private async Task HandleRowClick(TItem item, int index, MouseEventArgs e)
    {
        if (e.ShiftKey && hasLastSelected)
        {
            var lastIndex = filteredItems.IndexOf(lastSelected);
            if (lastIndex >= 0)
            {
                var start = Math.Min(lastIndex, index);
                var end = Math.Max(lastIndex, index);
                if (!e.CtrlKey && !e.MetaKey) _selected.Clear();
                for (int i = start; i <= end; i++)
                    if (!_selected.Contains(filteredItems[i])) _selected.Add(filteredItems[i]);
                await NotifySelectionChangedAsync();
                return;
            }
        }

        if (SelectionMode == DataGridSelectionMode.Single)
        {
            if (e.CtrlKey || e.MetaKey)
            {
                if (_selected.Contains(item)) _selected.Clear();
                else { _selected.Clear(); _selected.Add(item); }
            }
            else
            {
                _selected.Clear();
                _selected.Add(item);
            }
        }
        else if (e.CtrlKey || e.MetaKey)
        {
            if (!_selected.Remove(item)) _selected.Add(item);
        }
        else
        {
            _selected.Clear();
            _selected.Add(item);
        }

        lastSelected = item;
        hasLastSelected = true;
        await NotifySelectionChangedAsync();
        await OnRowClick.InvokeAsync(item);
    }

    private async Task HandleRowDoubleClick(TItem item) => await OnRowDoubleClick.InvokeAsync(item);

    #endregion

    #region Действия

    private bool CanExecute(DataGridAction<TItem> action)
    {
        if (action.CanExecute is not null) return action.CanExecute(_selected);
        return _selected.Count >= action.MinSelection;
    }

    private async Task ExecuteActionAsync(DataGridAction<TItem> action)
    {
        CloseContextMenu();
        if (!CanExecute(action)) return;
        if (action.Handler is not null) await action.Handler(_selected.ToList());
    }

    private bool HasUtilityActions => ShowResetSort || ShowResetColumnWidths;

    #endregion

    #region Контекстное меню и настройки

    private void OnRowContextMenu(TItem item, MouseEventArgs e)
    {
        if (!_selected.Contains(item))
        {
            _selected.Clear(); _selected.Add(item);
            lastSelected = item; hasLastSelected = true;
            _ = NotifySelectionChangedAsync();
        }
        contextMenuX = e.ClientX; contextMenuY = e.ClientY;
        contextMenuVisible = true;
    }
    private void CloseContextMenu() { contextMenuVisible = false; hintOpen = false; settingsMenuOpen = false; exportMenuOpen = false; }
    private void ClosePopovers() { hintOpen = false; settingsMenuOpen = false; exportMenuOpen = false; }

    private void ToggleSettingsMenu()
    {
        settingsMenuOpen = !settingsMenuOpen;
        if (settingsMenuOpen) { hintOpen = false; exportMenuOpen = false; }
    }

    private void ToggleHint()
    {
        hintOpen = !hintOpen;
        if (hintOpen) { settingsMenuOpen = false; exportMenuOpen = false; }
    }

    private void ToggleExportMenu()
    {
        exportMenuOpen = !exportMenuOpen;
        if (exportMenuOpen) { settingsMenuOpen = false; hintOpen = false; }
    }

    #endregion

    #region Экспорт

    /// <summary>Экспорт из выпадающего меню: меню закрывается до скачивания.</summary>
    private async Task ExportCsvFromMenu()
    {
        exportMenuOpen = false;
        await ExportToCsv();
    }

    /// <summary>Экспорт из выпадающего меню: меню закрывается до скачивания.</summary>
    private async Task ExportJsonFromMenu()
    {
        exportMenuOpen = false;
        await ExportToJson();
    }

    private async Task ExportToCsv()
    {
        var itemsToExport = ExportItems();
        if (itemsToExport.Count == 0) return;

        var sb = new StringBuilder();
        var headers = Columns.Select(c => $"\"{c.Title.Replace("\"", "\"\"")}\"");
        sb.AppendLine(string.Join(";", headers));

        foreach (var item in itemsToExport)
        {
            var cells = Columns.Select(c =>
            {
                var text = c.FilterText?.Invoke(item) ?? c.Value?.Invoke(item)?.ToString() ?? "";
                return $"\"{text.Replace("\"", "\"\"")}\"";
            });
            sb.AppendLine(string.Join(";", cells));
        }

        var filename = $"{ExportBaseName()}_{DateTime.Now:yyyyMMdd_HHmm}.csv";

        if (resizeModule != null)
        {
            await resizeModule.InvokeVoidAsync("downloadFile", filename, sb.ToString());
        }
    }

    private async Task ExportToJson()
    {
        var itemsToExport = ExportItems();
        if (itemsToExport.Count == 0) return;

        var rows = itemsToExport.Select(item => Columns.ToDictionary(
            c => c.Title,
            c => c.FilterText?.Invoke(item) ?? c.Value?.Invoke(item)?.ToString() ?? ""));

        // UnsafeRelaxedJsonEscaping: иначе кириллица экранируется в \uXXXX и файл нечитаем глазами.
        var json = JsonSerializer.Serialize(rows, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
        var filename = $"{ExportBaseName()}_{DateTime.Now:yyyyMMdd_HHmm}.json";

        if (resizeModule != null)
        {
            await resizeModule.InvokeVoidAsync("downloadJsonFile", filename, json);
        }
    }

    /// <summary>Выделенные строки, а если ничего не выделено — все строки с учётом фильтров и сортировки.</summary>
    private List<TItem> ExportItems() =>
        _selected.Count > 0 ? _selected.ToList() : filteredItems.ToList();

    /// <summary>
    /// Базовое имя файла экспорта. Если ExportFileName не задан явно,
    /// берётся из URL: /reports/user-activity -> export_reports_user_activity.
    /// </summary>
    private string ExportBaseName()
    {
        var baseName = ExportFileName;
        if (string.IsNullOrWhiteSpace(baseName) || baseName == "export")
        {
            var path = NavManager.ToBaseRelativePath(NavManager.Uri).Split('?')[0].TrimEnd('/');
            if (string.IsNullOrWhiteSpace(path))
                path = "home";

            // Меняем слеши и дефисы на подчёркивания, убираем недопустимые символы
            baseName = path.Replace('/', '_').Replace('-', '_');
            // Убираем GUID из URL (например, /users/123e4567-e89b... -> users_id)
            if (Guid.TryParse(baseName.Split('_').Last(), out _))
            {
                var parts = baseName.Split('_');
                parts[^1] = "id";
                baseName = string.Join("_", parts);
            }
        }

        return baseName.StartsWith("export_", StringComparison.OrdinalIgnoreCase)
            ? baseName
            : "export_" + baseName;
    }

    #endregion

    #region Клавиатура

    private void OnKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Escape")
        {
            if (hintOpen) { hintOpen = false; return; }
            if (settingsMenuOpen) { settingsMenuOpen = false; return; }
            if (exportMenuOpen) { exportMenuOpen = false; return; }
            if (contextMenuVisible) CloseContextMenu();
            else if (filterMenuVisible) CloseFilterMenu();
            else _ = ClearSelection();
        }
        if (e.Key == "a" && e.CtrlKey && SelectionMode == DataGridSelectionMode.Multiple)
        {
            foreach (var p in filteredItems) if (!_selected.Contains(p)) _selected.Add(p);
            _ = NotifySelectionChangedAsync();
        }
    }

    #endregion

    #region Пагинация

    private int currentPage = 1;
    private readonly List<TItem> pageItems = new();
    private int TotalPages => Math.Max(1, (TotalRows + _pageSize - 1) / _pageSize);
    private int TotalRows => IsServerSidePaging ? TotalCount : filteredItems.Count;

    private void RebuildPage()
    {
        // В серверном режиме Items уже ограничен одной страницей.
        if (IsServerSidePaging)
        {
            pageItems.Clear();
            pageItems.AddRange(Items);
            return;
        }

        var skip = (currentPage - 1) * _pageSize;
        pageItems.Clear();
        pageItems.AddRange(filteredItems.Skip(skip).Take(_pageSize));
    }

    private IEnumerable<int> VisiblePages()
    {
        const int window = 5;
        int start = Math.Max(1, currentPage - window / 2);
        int end = Math.Min(TotalPages, start + window - 1);
        start = Math.Max(1, end - window + 1);
        for (int i = start; i <= end; i++) yield return i;
    }

    private async Task GoToPage(int page)
    {
        var clamped = Math.Clamp(page, 1, TotalPages);
        if (clamped == currentPage) return;
        currentPage = clamped;

        if (IsServerSidePaging)
        {
            await RequestPageAsync();
            return;
        }

        RebuildPage();
        StateHasChanged();
    }

    private Task FirstPage() => GoToPage(1);
    private Task PrevPage() => GoToPage(currentPage - 1);
    private Task NextPage() => GoToPage(currentPage + 1);
    private Task LastPage() => GoToPage(TotalPages);

    /// <summary>
    /// Сообщает странице-владельцу номер страницы, размер и сортировку.
    /// Применяется только в режиме <see cref="IsServerSidePaging"/>.
    /// </summary>
    private Task RequestPageAsync()
    {
        var sort = sortCriteria.FirstOrDefault();
        string? sortColumn = null;
        var sortDescending = false;

        if (sort.ColId is not null)
        {
            var column = Columns.FirstOrDefault(c => c.Id == sort.ColId);
            sortColumn = column?.ServerSortKey;
            sortDescending = !sort.Ascending;
        }

        // DIAGNOSTICA (на время отладки): реальные фильтры, которые уходят в OnPageRequest.
        Console.WriteLine($"[DataGrid] RequestPage page={currentPage} size={_pageSize} sort={sortColumn} desc={sortDescending} filters={filterClauses.Count}: [{string.Join("; ", filterClauses.Select(c => $"{c.ColumnId}:{c.Operator}:{c.Value}"))}]");

        return OnPageRequest.InvokeAsync(
            new DataGridPageRequest(currentPage, _pageSize, sortColumn, sortDescending,
                filterClauses.Select(c => c.Clone()).ToList()));
    }

    private async Task OnPageSizeChanged(ChangeEventArgs e)
    {
        if (int.TryParse(e.Value?.ToString(), out var size) && size > 0)
        {
            _pageSize = size;
            currentPage = 1;

            if (IsServerSidePaging) await RequestPageAsync();
            else RebuildPage();

            try
            {
                if (resizeModule != null)
                    await resizeModule.InvokeVoidAsync("setItem", "dataGrid_pageSize", size);
            }
            catch { }

            StateHasChanged();
        }
    }

    #endregion

    #region Панель фильтров

    private void OpenNewFilter()
    {
        editingIndex = -1;
        var firstCol = FilterableColumns().FirstOrDefault();
        editingClause = new FilterClause
        {
            ColumnId = GetFilterKey(firstCol) ?? "",
            Operator = FilterOperator.Contains
        };
        NormalizeOperatorForColumn(); operatorMenuOpen = false; filterMenuVisible = true;
    }
    private void EditFilter(int index)
    {
        if (index < 0 || index >= filterClauses.Count) return;
        editingIndex = index; editingClause = filterClauses[index].Clone(); operatorMenuOpen = false; filterMenuVisible = true;
    }
    private void CloseFilterMenu() { operatorMenuOpen = false; filterMenuVisible = false; }
    private async Task RemoveFilter(FilterClause c)
    {
        filterClauses.Remove(c);
        currentPage = 1;
        RefreshFiltered();
        await NotifyFiltersOrPageRequestAsync();
    }

    private async Task ClearFilters()
    {
        filterClauses.Clear();
        currentPage = 1;
        RefreshFiltered();
        await NotifyFiltersOrPageRequestAsync();
    }

    private async Task ApplyFilter()
    {
        // DIAGNOSTICA (на время отладки): что реально приходит в фильтр.
        Console.WriteLine($"[DataGrid] ApplyFilter col={editingClause.ColumnId} op={editingClause.Operator} value=[{editingClause.Value}] value2=[{editingClause.Value2}]");
        if (string.IsNullOrEmpty(editingClause.ColumnId)) { CloseFilterMenu(); return; }
        if (editingClause.Operator == FilterOperator.Between)
        {
            if (string.IsNullOrWhiteSpace(editingClause.Value) || string.IsNullOrWhiteSpace(editingClause.Value2)) { CloseFilterMenu(); return; }
            // Дата из datepicker приходит как yyyy-MM-dd: лексикографический порядок совпадает с хронологическим.
            if (string.CompareOrdinal(editingClause.Value, editingClause.Value2) > 0)
                (editingClause.Value, editingClause.Value2) = (editingClause.Value2, editingClause.Value);
        }
        else if (!IsValueless(editingClause.Operator) && string.IsNullOrWhiteSpace(editingClause.Value)) { CloseFilterMenu(); return; }
        if (editingIndex >= 0 && editingIndex < filterClauses.Count) filterClauses[editingIndex] = editingClause.Clone();
        else filterClauses.Add(editingClause.Clone());
        CloseFilterMenu(); currentPage = 1; RefreshFiltered(); StateHasChanged();
        await NotifyFiltersOrPageRequestAsync();
    }

    private void OnColumnChanged(ChangeEventArgs e) { editingClause.ColumnId = e.Value?.ToString() ?? ""; NormalizeOperatorForColumn(); }

    private void OnInputValue(ChangeEventArgs e)
    {
        // DIAGNOSTICA (на время отладки): реально приходит ли текст из input.
        Console.WriteLine($"[DataGrid] Input col={editingClause.ColumnId} type={InputType()} value=[{e.Value}]");
        editingClause.Value = e.Value?.ToString();
    }
    private void SelectOperator(FilterOperator op) { editingClause.Operator = op; if (IsValueless(op)) { editingClause.Value = null; editingClause.Value2 = null; } if (op != FilterOperator.Between) editingClause.Value2 = null; operatorMenuOpen = false; }
    private void ToggleOperatorMenu() => operatorMenuOpen = !operatorMenuOpen;

    #endregion

    #region Вспомогательные методы фильтра

    private IEnumerable<DataGridColumn<TItem>> FilterableColumns()
        => Columns.Where(c => c.CanFilter);

    private DataGridColumn<TItem>? CurrentEditingColumn()
        => FilterableColumns().FirstOrDefault(c => c.Id == editingClause.ColumnId
                                              || c.ServerSortKey == editingClause.ColumnId)
           ?? Columns.FirstOrDefault(c => c.Id == editingClause.ColumnId
                                        || c.ServerSortKey == editingClause.ColumnId);

    private string? GetFilterKey(DataGridColumn<TItem>? col)
        => col is null ? null : col.ServerSortKey ?? col.Id;

    private async Task NotifyFiltersOrPageRequestAsync()
    {
        if (IsServerSidePaging)
        {
            // В серверном режиме данные подгружает страница через OnPageRequest,
            // который получает filterClauses. Сразу же уведомляем и OnFiltersChanged,
            // чтобы страницы, которые читают фильтры самому (как /users), тоже успели обновиться.
            await OnFiltersChanged.InvokeAsync(filterClauses.Select(c => c.Clone()).ToList());
            await RequestPageAsync();
        }
        else
        {
            await NotifyFiltersChangedAsync();
        }
    }

    private async Task NotifyFiltersChangedAsync()
        => await OnFiltersChanged.InvokeAsync(filterClauses.Select(c => c.Clone()).ToList());

    private IReadOnlyList<FilterOperator> OpsForColumn(DataGridColumn<TItem> col)
    {
        var ops = OpsFor(col.FilterKind);
        return col.AllowedOperators is null ? ops : ops.Where(col.AllowedOperators.Contains).ToArray();
    }

    private void NormalizeOperatorForColumn()
    {
        var col = CurrentEditingColumn(); if (col is null) return;
        var ops = OpsForColumn(col);
        if (ops.Count == 0) return;
        if (!ops.Contains(editingClause.Operator))
        {
            editingClause.Operator = col.DefaultFilterOperator is { } def && ops.Contains(def) ? def : ops[0];
            editingClause.Value = null;
            editingClause.Value2 = null;
        }
    }

    private IEnumerable<FilterOperator> AvailableOperators()
    {
        var col = CurrentEditingColumn();
        return col is null ? Array.Empty<FilterOperator>() : OpsForColumn(col);
    }

    private static FilterOperator[] OpsFor(FilterKind kind) => kind switch
    {
        FilterKind.Text =>
        [
        FilterOperator.Contains, FilterOperator.NotContains, FilterOperator.StartsWith, FilterOperator.NotStartsWith,
        FilterOperator.EndsWith, FilterOperator.NotEndsWith, FilterOperator.In, FilterOperator.NotIn,
        FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.IsEmpty, FilterOperator.IsNotEmpty
        ],
        FilterKind.Number =>
        [
        FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.Greater, FilterOperator.GreaterOrEqual,
        FilterOperator.Less, FilterOperator.LessOrEqual, FilterOperator.IsEmpty, FilterOperator.IsNotEmpty
        ],
        FilterKind.Date =>
        [
            FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.Greater, FilterOperator.GreaterOrEqual,
                FilterOperator.Less, FilterOperator.LessOrEqual, FilterOperator.Between,
                FilterOperator.IsEmpty, FilterOperator.IsNotEmpty
        ],
        FilterKind.Bool => [FilterOperator.IsTrue, FilterOperator.IsFalse],
        FilterKind.Enum =>
        [
        FilterOperator.Equals, FilterOperator.NotEquals, FilterOperator.In, FilterOperator.NotIn,
        FilterOperator.IsEmpty, FilterOperator.IsNotEmpty
        ],
        _ => [FilterOperator.Contains]
    };

    private static bool IsValueless(FilterOperator op) =>
        op is FilterOperator.IsEmpty or FilterOperator.IsNotEmpty or FilterOperator.IsTrue or FilterOperator.IsFalse;

    private string OperatorMenuLabel(FilterOperator op)
    {
        // Динамический ключ: op — переменная runtime (FilterOperator), поэтому nameof неприменим.
        // Ключи в resx имеют вид DataGrid.Operator.Equals, DataGrid.Operator.Contains и т.д.
        return op switch
        {
            FilterOperator.Equals or FilterOperator.NotEquals or FilterOperator.Greater or
            FilterOperator.GreaterOrEqual or FilterOperator.Less or FilterOperator.LessOrEqual or
            FilterOperator.Between or FilterOperator.IsTrue or FilterOperator.IsFalse or
            FilterOperator.Contains or FilterOperator.NotContains or FilterOperator.StartsWith or
            FilterOperator.NotStartsWith or FilterOperator.EndsWith or FilterOperator.NotEndsWith or
            FilterOperator.In or FilterOperator.NotIn or FilterOperator.IsEmpty or FilterOperator.IsNotEmpty
                => L[$"DataGrid.Operator.{op}"],
            _ => op.ToString()
        };
    }

    private string FormatChip(FilterClause c)
    {
        var col = FilterableColumns().FirstOrDefault(x => x.Id == c.ColumnId
                                                       || x.ServerSortKey == c.ColumnId)
                  ?? Columns.FirstOrDefault(x => x.Id == c.ColumnId
                                               || x.ServerSortKey == c.ColumnId);
        var title = col?.Title ?? "?";
        if (IsValueless(c.Operator)) return $"{title} {OperatorMenuLabel(c.Operator)}";
        if (c.Operator == FilterOperator.Between)
            return $"{title} {OperatorMenuLabel(c.Operator)} {c.Value} {L[nameof(SharedResourceKeys.DataGrid_BetweenAnd)]} {c.Value2}";
        var val = col?.FilterKind == FilterKind.Bool
            ? (c.Value == "true" ? L[nameof(SharedResourceKeys.DataGrid_Yes)] : L[nameof(SharedResourceKeys.DataGrid_No)])
            : $"«{c.Value}»";
        if (col?.FilterKind is FilterKind.Number or FilterKind.Date) val = c.Value ?? "";
        return $"{title} {OperatorMenuLabel(c.Operator)} {val}";
    }

    private string? InputPlaceholder()
    {
        var col = CurrentEditingColumn(); if (col is null) return null;
        if (col.FilterKind == FilterKind.Date) return null;
        if (editingClause.Operator is FilterOperator.In or FilterOperator.NotIn)
            return L[nameof(SharedResourceKeys.DataGrid_Placeholder_InList)];
        var sample = Items.Select(i => col.FilterText?.Invoke(i) ?? col.Value?.Invoke(i)?.ToString()).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
        if (!string.IsNullOrWhiteSpace(sample)) { if (sample.Length > 40) sample = sample[..40] + "…"; return L[nameof(SharedResourceKeys.DataGrid_Placeholder_Example), sample]; }
        return L[nameof(SharedResourceKeys.DataGrid_Placeholder_ForColumn), col.Title];
    }

    private string InputType() => CurrentEditingColumn()?.FilterKind switch { FilterKind.Number => "number", FilterKind.Date => "date", _ => "text" };

    #endregion

    #region Подсказка

    /// <summary>Текст подсказки: переданный или стандартный из ресурсов; пустая строка скрывает кнопку.</summary>
    private string EffectiveHint => Hint ?? L[nameof(SharedResourceKeys.DataGrid_DefaultHint)];

    private bool HasHint => !string.IsNullOrEmpty(EffectiveHint);

    private string[] HintLines()
    {
        if (string.IsNullOrWhiteSpace(EffectiveHint)) return Array.Empty<string>();
        return EffectiveHint.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
    }
    #endregion
}