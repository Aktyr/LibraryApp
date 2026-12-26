using Microsoft.AspNetCore.HttpOverrides;

namespace WebAPI;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Регистрация сервисов через DI
        builder.Services.AddAllServices();

        // Фоновый обработчик outbox-писем (ETAП 5b).
        builder.Services.AddHostedService<EmailOutboxWorker>();

        builder.Services.AddAuthorization();
        //builder.Services.AddControllers();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(c =>
        {
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "JWT из POST /api/auth/login. Вставлять без префикса 'Bearer '."
            });

            c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });
        });

        builder.Services.AddTransient<GlobalExceptionHandlingMiddleware>();

        // Источники (origin) фронтенда задаются конфигурацией (Cors:AllowedOrigins /
        // env Cors__AllowedOrigins__0). В production пустой список — кросс-доменные
        // запросы запрещены; локальные адреса прописаны в appsettings.Development.json.
        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        builder.Services.AddCors(options =>
        {
            options.AddPolicy("BlazorClient", policy =>
            {
                if (allowedOrigins.Length > 0)
                    policy.WithOrigins(allowedOrigins);

                policy.AllowAnyHeader().AllowAnyMethod();
            });
        });


        // TLS терминируется reverse-proxy: доверяем X-Forwarded-* от прокси.
        // Приложение опубликовано только в internal/loopback-сети, снаружи
        // доступно лишь через proxy, поэтому чистим список доверенных прокси.
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                                     | ForwardedHeaders.XForwardedProto
                                     | ForwardedHeaders.XForwardedHost;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        var app = builder.Build();

        // Одноразовый runner миграций для production: применяет миграции и выходит,
        // не поднимая веб-сервер. Запуск: dotnet WebAPI.dll --migrate
        if (args.Contains("--migrate", StringComparer.OrdinalIgnoreCase))
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            using (var scope = app.Services.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<LibraryContext>();
                var pending = dbContext.Database.GetPendingMigrations().ToList();

                if (pending.Count == 0)
                {
                    Console.WriteLine("Нет неприменённых миграций.");
                }
                else
                {
                    Console.WriteLine($"Применяю миграции: {string.Join(", ", pending)}");
                    dbContext.Database.Migrate();
                    Console.WriteLine($"Миграции применены: {pending.Count}.");
                }
            }

            await app.DisposeAsync();
            return;
        }

        app.UseForwardedHeaders();
        app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

        // Применяем миграции при запуске
        using (var scope = app.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<LibraryContext>();
            if (app.Environment.IsDevelopment())
                dbContext.Database.Migrate();
        }

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        if (!app.Environment.IsDevelopment())
        {
            // HSTS только в production-контуре: локальный HTTPS использует
            // dev-сертификат, и браузер не должен запоминать его навсегда.
            app.UseHsts();
        }

        app.UseHttpsRedirection();

        app.UseCors("BlazorClient");
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHybridEndpoints();

        // Проверка SMTP-конфига при старте: вкл/выкл, host:port, TLS-режим, auth да/нет.
        using (var scope = app.Services.CreateScope())
        {
            var emailService = scope.ServiceProvider.GetRequiredService<INotificationService>();
            emailService.LogSmtpConfiguration();
        }

        app.Run();
    }
}