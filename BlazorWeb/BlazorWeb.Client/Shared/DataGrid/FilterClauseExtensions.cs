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
    /// </summary>
    public static string? GetStringValue(this IReadOnlyList<FilterClause> clauses, string columnId)
    {
        var clause = clauses.FirstOrDefault(c => c.ColumnId == columnId);
        if (clause is null) return null;
        if (clause.Operator is FilterOperator.Contains or FilterOperator.StartsWith or FilterOperator.EndsWith
            or FilterOperator.Equals or FilterOperator.NotEquals
            or FilterOperator.Greater or FilterOperator.GreaterOrEqual
            or FilterOperator.Less or FilterOperator.LessOrEqual)
        {
            return string.IsNullOrWhiteSpace(clause.Value) ? null : clause.Value;
        }
        return null;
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
