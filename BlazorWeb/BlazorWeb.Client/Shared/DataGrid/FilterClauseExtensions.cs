using System.Globalization;

namespace BlazorWeb.Components.Shared.DataGrid;

/// <summary>Разбор чип-фильтров DataGrid для серверных запросов.</summary>
public static class FilterClauseExtensions
{
    /// <summary>
    /// Извлекает диапазон дат из условия по колонке периода.
    /// Значения date-инпута приходят в формате yyyy-MM-dd.
    /// </summary>
    public static (DateTime? From, DateTime? To) GetDateRange(this IReadOnlyList<FilterClause> clauses, string columnId)
    {
        var clause = clauses.FirstOrDefault(c => c.ColumnId == columnId);
        if (clause is null) return (null, null);

        DateTime? Parse(string? value) =>
            DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) ? date : null;

        return clause.Operator switch
        {
            FilterOperator.Between => (Parse(clause.Value), Parse(clause.Value2)),
            FilterOperator.Greater or FilterOperator.GreaterOrEqual => (Parse(clause.Value), null),
            FilterOperator.Less or FilterOperator.LessOrEqual => (null, Parse(clause.Value)),
            FilterOperator.Equals => (Parse(clause.Value), Parse(clause.Value)),
            _ => (null, null)
        };
    }

    /// <summary>
    /// Извлекает значение перечисления из условия «равно» по колонке.
    /// Неизвестное или пустое значение даёт null — фильтр не применяется.
    /// </summary>
    public static TEnum? GetEnumValue<TEnum>(this IReadOnlyList<FilterClause> clauses, string columnId)
        where TEnum : struct, Enum
    {
        var clause = clauses.FirstOrDefault(c => c.ColumnId == columnId);
        if (clause is null || clause.Operator != FilterOperator.Equals) return null;

        return Enum.TryParse<TEnum>(clause.Value, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : null;
    }

    /// <summary>
    /// Извлекает строковое значение из условия по колонке (для фильтров с литералом).
    /// Принимает как операторы с литералом (Contains/StartsWith/EndsWith/Equals/...),
    /// так и «без оператора» (как для дат) — несуществующий/пустой оператор даёт null.
    /// </summary>
    public static string? GetStringValue(this IReadOnlyList<FilterClause> clauses, string columnId)
    {
        var clause = clauses.FirstOrDefault(c => c.ColumnId == columnId);
        if (clause is null) return null;

        // Если оператор «не требует значения» — фильтр не применяется.
        if (clause.Operator is FilterOperator.IsEmpty or FilterOperator.IsNotEmpty
            or FilterOperator.IsTrue or FilterOperator.IsFalse)
            return null;

        // Для операторов сравнения/потомка строк нужно текст, иначе null.
        if (clause.Operator is FilterOperator.In or FilterOperator.NotIn)
            return null;

        return string.IsNullOrWhiteSpace(clause.Value) ? null : clause.Value;
    }

    /// <summary>
    /// Извлекает целое число из условия по колонке. Нет значения — null.
    /// </summary>
    public static int? GetIntValue(this IReadOnlyList<FilterClause> clauses, string columnId)
    {
        var text = clauses.GetStringValue(columnId);
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            return value;
        return null;
    }

    /// <summary>
    /// Извлекает Guid из условия по колонке. Нет значения — null.
    /// </summary>
    public static Guid? GetGuidValue(this IReadOnlyList<FilterClause> clauses, string columnId)
    {
        var text = clauses.GetStringValue(columnId);
        if (Guid.TryParse(text, out var value))
            return value;
        return null;
    }

    /// <summary>
    /// Извлекает оператор условия по колонке. Нет условия — null.
    /// </summary>
    public static FilterOperator? GetOperator(this IReadOnlyList<FilterClause> clauses, string columnId)
    {
        var clause = clauses.FirstOrDefault(c => c.ColumnId == columnId);
        return clause?.Operator;
    }

    /// <summary>
    /// Извлекает булево значение из условия по колонке. Нет значения — null.
    /// </summary>
    public static bool? GetBoolValue(this IReadOnlyList<FilterClause> clauses, string columnId)
    {
        var clause = clauses.FirstOrDefault(c => c.ColumnId == columnId);
        if (clause is null) return null;
        return clause.Operator switch
        {
            FilterOperator.IsTrue => true,
            FilterOperator.IsFalse => false,
            FilterOperator.Equals or FilterOperator.NotEquals
                or FilterOperator.Greater or FilterOperator.GreaterOrEqual
                or FilterOperator.Less or FilterOperator.LessOrEqual
                => bool.TryParse(clause.Value, out var bv) ? bv : null,
            _ => null
        };
    }
}
