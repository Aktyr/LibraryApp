using System.Globalization;

namespace LibApp.Core.Enums;

public static class AuditActionTypeExtensions
{
    /// <summary>Подпись действия аудита; культура по умолчанию — текущая UI-культура.</summary>
    public static string DisplayName(this AuditActionType type, CultureInfo? culture = null)
        => EnumLabels.For(type, culture);
}
