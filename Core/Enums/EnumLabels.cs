using System.Globalization;
using System.Resources;

namespace LibApp.Core.Enums;

/// <summary>
/// Локализованные подписи значений enum для отображения в UI.
/// Тексты лежат в <c>Resources/EnumMessages.resx</c> (нейтральный русский)
/// и <c>EnumMessages.en.resx</c>; ключ ресурса — <c>{Тип}_{Значение}</c>.
/// Для аудита и ответов API, где формулировки должны быть стабильными,
/// передавайте культуру явно (<see cref="CultureInfo.InvariantCulture"/> — нейтральный русский).
/// </summary>
public static class EnumLabels
{
    private static readonly ResourceManager ResourceManager =
        new("LibApp.Core.Resources.EnumMessages", typeof(EnumLabels).Assembly);

    public static string For<TEnum>(TEnum value, CultureInfo? culture = null)
        where TEnum : struct, Enum
    {
        var effectiveCulture = culture ?? CultureInfo.CurrentUICulture;
        var key = $"{typeof(TEnum).Name}_{value}";
        return ResourceManager.GetString(key, effectiveCulture) ?? value.ToString();
    }
}
