using Microsoft.AspNetCore.Components;

namespace BlazorWeb.Components.Shared.DataGrid;

/// <summary>
/// Описание колонки грида: заголовок, ширина, доступ к значению,
/// шаблон рендера и параметры фильтрации.
/// </summary>
public class DataGridColumn<TItem>
{
    private string? _id;

    /// <summary>
    /// Уникальный идентификатор колонки.
    /// Используется для хранения ширины, состояния сортировки и фильтров.
    /// Если не задан явно, генерируется стабильно из <see cref="Title"/>.
    /// </summary>
    public string Id
    {
        get => _id ?? MakeStableId(Title);
        set => _id = value;
    }

    private static string MakeStableId(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return Guid.NewGuid().ToString("N");
        var clean = string.Concat(title.Where(c => char.IsLetterOrDigit(c) || c == '_'));
        return clean.Length > 0 ? clean : Guid.NewGuid().ToString("N");
    }

    /// <summary>Заголовок колонки.</summary>
    public string Title { get; set; } = "";

    /// <summary>Начальная ширина колонки в пикселях.</summary>
    public double Width { get; set; } = 150;

    /// <summary>Минимальная ширина при ресайзе, в пикселях.</summary>
    public double MinWidth { get; set; } = 50;

    /// <summary>Разрешить изменение ширины пользователем.</summary>
    public bool Resizable { get; set; } = true;

    /// <summary>Разрешить сортировку по этой колонке.</summary>
    public bool Sortable { get; set; } = true;

    /// <summary>Дополнительный CSS-класс для ячейки &lt;td&gt;.</summary>
    public string? CssClass { get; set; }

    /// <summary>
    /// Значение ячейки.
    /// Используется для вывода по умолчанию, для сортировки
    /// (если не задан <see cref="SortKey"/>) и как fallback для фильтра.
    /// </summary>
    public Func<TItem, IComparable?>? Value { get; set; }

    /// <summary>
    /// Отдельный ключ сортировки, если он отличается от <see cref="Value"/>.
    /// </summary>
    public Func<TItem, IComparable?>? SortKey { get; set; }

    /// <summary>
    /// Имя поля сортировки на сервере. В режиме
    /// <see cref="DataGrid{TItem}.IsServerSidePaging"/> колонка,
    /// у которой ключ не задан, не сортируется.
    /// </summary>
    public string? ServerSortKey { get; set; }

    /// <summary>
    /// Строка, по которой колонка участвует в строке быстрого поиска
    /// и в операторах сравнения строк.
    /// Если не задана — берётся <c>Value(item)?.ToString()</c>.
    /// </summary>
    public Func<TItem, string?>? FilterText { get; set; }

    /// <summary>Кастомный рендер содержимого ячейки.</summary>
    public RenderFragment<TItem>? Template { get; set; }

    /// <summary>
    /// Тип данных колонки. Влияет на список доступных операторов фильтра
    /// и на вид поля ввода значения.
    /// </summary>
    public FilterKind FilterKind { get; set; } = FilterKind.Text;

    /// <summary>
    /// Тип перечисления, если FilterKind == FilterKind.Enum.
    /// Используется для генерации списка значений в выпадающем списке фильтра.
    /// </summary>
    public Type? EnumType { get; set; }

    /// <summary>
    /// Подпись значения перечисления в выпадающем списке фильтра.
    /// null — используется имя значения (<see cref="object.ToString"/>).
    /// Значение option остаётся сырым именем enum.
    /// </summary>
    public Func<Enum, string>? EnumLabel { get; set; }

    /// <summary>
    /// Разрешить фильтр по этой колонке в панели чипов.
    /// В серверном режиме страница сама решает, какие колонки она умеет
    /// фильтровать на сервере; остальные в меню «Добавить фильтр» не попадают.
    /// </summary>
    public bool CanFilter { get; set; } = true;

    /// <summary>
    /// Оператор по умолчанию для колонки в окне фильтра.
    /// null — берётся первый доступный оператор для <see cref="FilterKind"/>.
    /// </summary>
    public FilterOperator? DefaultFilterOperator { get; set; }

    /// <summary>
    /// Ограничение набора операторов фильтра для колонки.
    /// null — доступны все операторы для <see cref="FilterKind"/>.
    /// Нужно, когда серверная сторона поддерживает только часть операторов,
    /// например один выбор из перечисления.
    /// </summary>
    public IReadOnlyList<FilterOperator>? AllowedOperators { get; set; }
}