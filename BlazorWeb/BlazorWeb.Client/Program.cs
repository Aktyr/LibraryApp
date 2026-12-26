using BlazorWeb.Client.Localization;

namespace BlazorWeb.Client;

internal class Program
{
    static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);

        builder.Services.AddAuthorizationCore();
        builder.Services.AddLocalization();
        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddSingleton<AuthenticationStateProvider, PersistentAuthenticationStateProvider>();
        builder.Services.AddScoped<IUserManagementPolicy, UserManagementPolicy>();


        #region API-клиенты для компонентов Blazor.WebAssembly (через прокси-эндпоинты)
        builder.Services.AddScoped(sp => new HttpClient
        {
            BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
        });
        // todo регистрировать через DI ?
        builder.Services.AddScoped<IBookApiClient, BookApiClient>();
        builder.Services.AddScoped<IRoomApiClient, RoomApiClient>();
        builder.Services.AddScoped<IUserApiClient, UserApiClient>();
        builder.Services.AddScoped<IBorrowingApiClient, BorrowingApiClient>();
        builder.Services.AddScoped<IBorrowRequestApiClient, BorrowRequestApiClient>();
        builder.Services.AddScoped<IReportsApiClient, ReportsApiClient>();
        builder.Services.AddScoped<IBorrowingSettingsService, BorrowingSettingsService>();
        builder.Services.AddScoped<IPenaltySettingsService, PenaltySettingsService>();
        builder.Services.AddScoped<IAuditApiClient, AuditApiClient>();
        #endregion

        builder.Services.AddScoped<IConfirmService, ConfirmService>();
        builder.Services.AddScoped<IToastService, ToastService>();

        var host = builder.Build();
        // Культуру задаёт сервер в <html lang>; применяем её до первого рендера.
        await CultureBootstrap.InitializeAsync(host.Services);
        await host.RunAsync();
    }
}