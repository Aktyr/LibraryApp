using System.Globalization;
using Microsoft.JSInterop;

namespace BlazorWeb.Client.Localization;

/// <summary>
/// В WASM нет middleware запроса: язык выбирает сервер (cookie <c>.AspNetCore.Culture</c>
/// или Accept-Language) и публикует его в атрибуте <c>lang</c> корневого html (App.razor).
/// Здесь клиент применяет ту же культуру до первого рендера, чтобы <c>IStringLocalizer</c>
/// и форматтеры политик видели выбранный язык.
/// </summary>
public static class CultureBootstrap
{
    /// <summary>JS-функция из wwwroot/app-culture.js, возвращающая значение document.documentElement.lang.</summary>
    public const string GetCultureFunction = "libraryApp.getCulture";

    public static async Task InitializeAsync(IServiceProvider services)
    {
        var js = services.GetRequiredService<IJSRuntime>();

        string? name = null;
        try
        {
            name = await js.InvokeAsync<string?>(GetCultureFunction);
        }
        catch (JSException)
        {
            // Хелпер недоступен — применяем культуру по умолчанию.
        }

        var culture = SupportedCultures.Resolve(name);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
