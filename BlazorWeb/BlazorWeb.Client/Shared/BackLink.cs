using Microsoft.AspNetCore.Components;

namespace BlazorWeb.Client.Shared;

/// <summary>
/// Единый паттерн кнопки «назад»: адрес возврата берётся из query-параметра
/// <c>returnUrl</c>, если он задан, иначе используется fallback страницы.
/// </summary>
public static class BackLink
{
    public const string QueryKey = "returnUrl";

    /// <summary>
    /// Адрес для кнопки «назад»: локальный <c>returnUrl</c> из текущего query либо <paramref name="fallback"/>.
    /// </summary>
    public static string Resolve(NavigationManager nav, string fallback) =>
        GetReturnUrl(nav) ?? fallback;

    /// <summary>Задан ли в текущем URL <c>returnUrl</c> — для текста кнопки «назад».</summary>
    public static bool HasReturnUrl(NavigationManager nav) => GetReturnUrl(nav) is not null;

    /// <summary>
    /// Ссылка на другую страницу с текущим адресом в <c>returnUrl</c>: её кнопка «назад»
    /// вернёт сюда же, включая query.
    /// </summary>
    public static string Href(NavigationManager nav, string path)
    {
        var current = new Uri(nav.Uri).PathAndQuery;
        var separator = path.Contains('?') ? '&' : '?';
        return $"{path}{separator}{QueryKey}={Uri.EscapeDataString(current)}";
    }

    /// <summary>
    /// Локальный <c>returnUrl</c> из query. Внешние адреса отбрасываются,
    /// чтобы ссылка не стала open redirect.
    /// </summary>
    public static string? GetReturnUrl(NavigationManager nav)
    {
        var value = GetQueryValue(new Uri(nav.Uri), QueryKey);

        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!value.StartsWith('/') || value.StartsWith("//")) return null;
        if (value.Contains("://", StringComparison.Ordinal)) return null;

        return value;
    }

    // Microsoft.AspNetCore.WebUtilities недоступен в WASM — парсим вручную.
    private static string? GetQueryValue(Uri uri, string key)
    {
        var query = uri.Query;
        if (string.IsNullOrEmpty(query)) return null;

        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = pair.IndexOf('=');
            if (idx < 0) continue;

            var k = Uri.UnescapeDataString(pair[..idx]);
            if (!string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) continue;

            return Uri.UnescapeDataString(pair[(idx + 1)..]);
        }

        return null;
    }
}
