# Интеграционные тесты

Тесты в этом проекте поднимают реальный хост `WebAPI` через `WebApplicationFactory`
с настоящими EF Core и PostgreSQL (миграции применяются на старте), чтобы проверить
SQL-трансляцию, UTC-конвертеры и ограничения БД, которые не видны на `FakeRepository`.

Тестам нужна временная БД: на каждый прогон создаётся и удаляется отдельная
`libapp_it_<guid>`. Строка подключения к служебной БД `postgres` берётся из переменной
окружения `LIBAPP_TEST_POSTGRES`:

```powershell
$env:LIBAPP_TEST_POSTGRES = 'Host=127.0.0.1;Port=5434;Database=postgres;Username=postgres;Password=<пароль>'
dotnet test IntegrationTests\IntegrationTests.csproj
```

Без переменной окружения тесты пропускаются (`Ignored`), обычный `dotnet test` не падает.
Секреты в код не записываются.
