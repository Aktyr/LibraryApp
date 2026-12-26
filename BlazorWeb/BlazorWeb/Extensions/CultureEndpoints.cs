using BlazorWeb.Client.Localization;
using Microsoft.AspNetCore.Localization;

namespace BlazorWeb.Extensions;

/// <summary>
/// Переключение языка интерфейса: ставит cookie <c>.AspNetCore.Culture</c> и возвращает
/// пользователя на исходную страницу. Ссылка на эндпоинт отключает enhanced navigation
/// (<c>data-enhance-nav="false"</c>), чтобы произошла полная перезагрузка и SSR/WASM
/// перечитали культуру.
/// </summary>
public static class CultureEndpoints
{
    public const string Path = "/culture/set";

    public static IEndpointRouteBuilder MapCultureEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path, (HttpContext context, string culture, string? redirectUrl) =>
        {
            if (!SupportedCultures.IsSupported(culture))
                return Results.BadRequest();

            context.Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                new CookieOptions
                {
                    Path = "/",
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    IsEssential = true,
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = context.Request.IsHttps
                });

            return Results.LocalRedirect(ToLocalPath(redirectUrl));
        });

        return endpoints;
    }

    /// <summary>
    /// Приводит <c>redirectUrl</c> к безопасному локальному пути: только путь от корня,
    /// без протокола-относительных ссылок (<c>//</c>), обратных слэшей и управляющих символов.
    /// Всё подозрительное заменяется на "/".
    /// </summary>
    public static string ToLocalPath(string? redirectUrl)
    {
        if (string.IsNullOrEmpty(redirectUrl) || redirectUrl[0] != '/')
            return "/";

        if (redirectUrl.Length > 1 && (redirectUrl[1] == '/' || redirectUrl[1] == '\\'))
            return "/";

        if (redirectUrl.Any(ch => ch == '\\' || char.IsControl(ch)))
            return "/";

        return redirectUrl;
    }
}
