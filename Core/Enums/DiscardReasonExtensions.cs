using System.Globalization;

namespace LibApp.Core.Enums;

public static class DiscardReasonExtensions
{
    /// <summary>
    /// Человекочитаемое название причины списания — для бейджей, пунктов select
    /// и текстов ответов API. Культура по умолчанию — текущая UI-культура;
    /// для аудита и API передавайте <see cref="CultureInfo.InvariantCulture"/>
    /// (нейтральный русский), чтобы записи не зависели от языка интерфейса.
    /// </summary>
    public static string DisplayName(this DiscardReason reason, CultureInfo? culture = null)
        => EnumLabels.For(reason, culture);
}
