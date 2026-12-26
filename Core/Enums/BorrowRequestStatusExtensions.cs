using System.Globalization;

namespace LibApp.Core.Enums;

public static class BorrowRequestStatusExtensions
{
    /// <summary>Подпись статуса заявки; культура по умолчанию — текущая UI-культура.</summary>
    public static string DisplayName(this BorrowRequestStatus status, CultureInfo? culture = null)
        => EnumLabels.For(status, culture);
}
