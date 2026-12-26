namespace LibApp.Core.Records;

/// <summary>
/// Идентификатор сущности. Сравним по значению, чтобы его можно было
/// использовать в <c>OrderBy</c>/<c>ThenBy</c> при стабильной серверной пагинации.
/// </summary>
public record Id(Guid Value) : IComparable<Id>
{
    public int CompareTo(Id? other)
        => other is null ? 1 : Value.CompareTo(other.Value);
}
