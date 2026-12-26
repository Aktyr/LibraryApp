using System.Globalization;
using System.Resources;

namespace LibApp.Core.Policies;

/// <summary>
/// Единая точка сборки текста ошибок политик из <c>Resources/PolicyMessages.resx</c>
/// (ключ ресурса — <see cref="PolicyErrorCode"/>). Культура — текущая UI-культура
/// или явно переданная; при отсутствии перевода сработает нейтральный ресурс.
/// </summary>
public static class PolicyErrorFormatter
{
    private static readonly ResourceManager ResourceManager =
        new("LibApp.Core.Resources.PolicyMessages", typeof(PolicyErrorFormatter).Assembly);

    public static string Format(PolicyError error, CultureInfo? culture = null)
    {
        var effectiveCulture = culture ?? CultureInfo.CurrentUICulture;
        var template = ResourceManager.GetString(error.Code.ToString(), effectiveCulture)
            ?? throw new InvalidOperationException(
                $"Для кода политики {error.Code} не найден ресурс PolicyMessages.{error.Code}");

        return error.Args.Length == 0
            ? template
            : string.Format(effectiveCulture, template, error.Args);
    }

    public static List<string> FormatAll(IEnumerable<PolicyError> errors, CultureInfo? culture = null)
        => errors.Select(e => Format(e, culture)).ToList();
}
