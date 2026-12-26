using System.Globalization;

namespace BlazorWeb.Client.Localization;

/// <summary>
/// Поддерживаемые языки интерфейса: единый источник для серверного RequestLocalization,
/// переключателя в NavMenu и инициализации культуры в WASM.
/// Нейтральный ресурс приложения — русский, поэтому культура по умолчанию — ru-RU.
/// </summary>
public static class SupportedCultures
{
    public const string Russian = "ru-RU";
    public const string English = "en-US";
    public const string Default = Russian;

    public static readonly IReadOnlyList<string> All = [Russian, English];

    public static bool IsSupported(string? name)
        => Find(name) is not null;

    /// <summary>Возвращает культуру по имени; для неподдерживаемого или пустого имени — культуру по умолчанию.</summary>
    public static CultureInfo Resolve(string? name)
        => new(Find(name) ?? Default);

    private static string? Find(string? name)
        => All.FirstOrDefault(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase));
}
