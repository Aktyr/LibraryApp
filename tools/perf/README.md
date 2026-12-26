# Замер p95 (этап 2)

Инструменты для воспроизводимого базового замера latency до оптимизаций.
Используется отдельная БД `libapp_perf` в контейнере `libapp-postgres`: dev-база `libapp` не затрагивается.

## Данные

`seed-perf.sql` наполняет пустую `libapp_perf`:

| Сущность | Строк |
| --- | ---: |
| Книги | 10 000 |
| Экземпляры (`RoomBook`) | 20 000 |
| Пользователи (читатели) | 5 000 |
| Выдачи (`UserRoomBook`) | 50 000 |
| Записи аудита | 100 000 |

`seed-perf-requests.sql` добавляет 20 000 заявок на выдачу поверх этого сида
(нужны пользователи и экземпляры из `seed-perf.sql`).

Скрипт отказывается работать не в `libapp_perf` и не наполняет базу повторно.

## Подготовка

Требуется запущенный контейнер Postgres и API, направленный на `libapp_perf`.

```powershell
# 1. Новая пустая БД
docker exec libapp-postgres psql -U postgres -c "CREATE DATABASE libapp_perf;"

# 2. API на отдельном порту; миграции применяются при старте
$env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Port=5434;Database=libapp_perf;Username=postgres;Password=$env:POSTGRES_PASSWORD"
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://localhost:7272'
dotnet run --project WebAPI --no-launch-profile

# 3. Тестовый администратор (пароль только для локальной perf-БД)
$body = @{
    email = 'perf-admin@library.local'; password = 'PerfAdmin123!'
    lastName = 'Perf'; firstName = 'Admin'; middleName = ''
    contactInfo = 'perf-admin@library.local'
} | ConvertTo-Json
Invoke-RestMethod -Uri 'http://localhost:7272/api/auth/register' -Method Post `
    -Body $body -ContentType 'application/json'

# 4. Повышение до Admin: токен выдаётся с ролью Reader, поэтому после UPDATE нужен повторный вход
docker exec libapp-postgres psql -U postgres -d libapp_perf -c 'UPDATE library."User" SET "Role"=''Admin'', "SubscriptionStatus"=''Active'' WHERE "Email"=''perf-admin@library.local'';'

# 5. Наполнение
docker cp tools/perf/seed-perf.sql libapp-postgres:/tmp/seed-perf.sql
docker exec libapp-postgres psql -U postgres -d libapp_perf -f /tmp/seed-perf.sql

# 6. Заявки на выдачу (для сценария requests)
docker cp tools/perf/seed-perf-requests.sql libapp-postgres:/tmp/seed-perf-requests.sql
docker exec libapp-postgres psql -U postgres -d libapp_perf -f /tmp/seed-perf-requests.sql
```

## Замер

`measure-p95.ps1` логинится по email/паролю, делает 3 прогревочных запроса (не входят в статистику),
затем `Requests` запросов с `Concurrency` параллельными воркерами. Считаются p50/p95/p99, max и средний размер ответа.

```powershell
.\tools\perf\measure-p95.ps1 -Endpoint catalog -Requests 200 -Concurrency 20 `
    -Email perf-admin@library.local -Password 'PerfAdmin123!'

.\tools\perf\measure-p95.ps1 -Endpoint books  -Requests 10 -Concurrency 3  -Email perf-admin@library.local -Password 'PerfAdmin123!'
.\tools\perf\measure-p95.ps1 -Endpoint users  -Requests 20 -Concurrency 5  -Email perf-admin@library.local -Password 'PerfAdmin123!'
.\tools\perf\measure-p95.ps1 -Endpoint audit  -Requests 6  -Concurrency 2  -Email perf-admin@library.local -Password 'PerfAdmin123!'
.\tools\perf\measure-p95.ps1 -Endpoint profile -Requests 100 -Concurrency 10 -Email perf-admin@library.local -Password 'PerfAdmin123!'

# ID любого читателя из сида: perf1@test.local
.\tools\perf\measure-p95.ps1 -Endpoint user-books -Requests 100 -Concurrency 10 -UserId <user-id> `
    -Email perf-admin@library.local -Password 'PerfAdmin123!'

# Доступные для выдачи экземпляры в профиле читателя (модалка «Доступные книги»)
.\tools\perf\measure-p95.ps1 -Endpoint available-books -Requests 100 -Concurrency 10 -UserId <user-id> `
    -Email perf-admin@library.local -Password 'PerfAdmin123!'

# Страница заявок на выдачу (библиотекарь/админ)
.\tools\perf\measure-p95.ps1 -Endpoint requests -Requests 100 -Concurrency 10 `
    -Email perf-admin@library.local -Password 'PerfAdmin123!'

# Сравнение вариантов pageSize: тот же сценарий, старый размер страницы 200
.\tools\perf\measure-p95.ps1 -Endpoint requests -Requests 50 -Concurrency 10 `
    -Path '/api/borrow-requests?pageNumber=1&pageSize=200&sortBy=created&sortDescending=true' `
    -Email perf-admin@library.local -Password 'PerfAdmin123!'
```

Сценарии: `catalog` — поиск с `pageSize=20`; `books` — полная выгрузка каталога (`GET /api/books`, из UI больше не вызывается,
эндпоинт остаётся для API-клиентов); `users` — страница пользователей `pageSize=20`; `audit` — страница журнала `pageSize=50`;
`profile` — `/api/users/my-profile`; `user-books` — выдачи конкретного читателя; `available-books` — страница
доступных экземпляров для читателя (`pageSize=10`, сортировка по названию); `requests` — страница заявок
на выдачу (`pageSize=25`, сортировка по дате создания). Параметр `-Path` подставляет произвольный путь
вместо сценария.

## Базовая линия (11.12.2026)

Локальный dev-контур, API на `http://localhost:7272`, отдельная БД. Цель ТЗ — p95 ≤ 500 мс.

| Сценарий | Запросов / конкурентность | p50, мс | p95, мс | p99, мс | Ответ |
| --- | --- | ---: | ---: | ---: | ---: |
| catalog (`pageSize=20`) | 200 / 20 | 12,3 | 43,7 | 58,1 | 15,8 КБ |
| books (10 000) | 10 / 3 | 795,4 | 933,1 | 933,1 | 7,9 МБ |
| users (5 000) | 20 / 5 | 1248,2 | 1278,0 | 1282,8 | 1,5 МБ |
| audit (100 000) | 6 / 2 | 907,8 | 1012,7 | 1012,7 | 40,4 МБ |
| profile | 100 / 10 | 5,5 | 6,2 | 7,3 | 0,4 КБ |
| user-books | 100 / 10 | 6,8 | 39,4 | 39,7 | 3,3 КБ |

Первый «холодный» запрос аудита занял ~58 с; в статистику не входит, но показывает стоимость
первичной материализации полной выгрузки. Узкие места для этапа 2 — `books`, `users`, `audit`:
полные выгрузки без пагинации. Каталог с постраничной выборкой и точечные профильные запросы уже укладываются в цель.

## После серверной пагинации (11.12.2026)

Те же сценарии и конкурентность, что в базовой линии. `users` и `audit` теперь отдают одну страницу
(`pageSize=20` и `50`), `Books.razor` использует `/api/search/books`, поэтому полная выгрузка книг
в UI больше не запрашивается.

| Сценарий | Запросов / конкурентность | p50, мс | p95, мс | p99, мс | Ответ |
| --- | --- | ---: | ---: | ---: | ---: |
| catalog (`pageSize=20`) | 200 / 20 | 10,7 | 26,7 | 42,4 | 15,8 КБ |
| books (10 000) | 10 / 3 | 701,0 | 815,5 | 815,5 | 7,9 МБ |
| users (`pageSize=20`) | 20 / 5 | 10,6 | 12,6 | 29,0 | 6,1 КБ |
| audit (`pageSize=50`) | 6 / 2 | 8,2 | 9,8 | 9,8 | 19,8 КБ |
| profile | 100 / 10 | 5,5 | 6,2 | 7,3 | 0,4 КБ |
| user-books | 100 / 10 | 6,8 | 39,4 | 39,7 | 3,3 КБ |

Остался один полноразмерный сценарий — `books` (`GET /api/books`). Из UI он больше не вызывается:
`Books.razor` ходит в `/api/search/books`, а `UserProfile` грузит книги пакетом `POST /api/books/batch`
только для экземпляров из комнат. Пакетный запрос не снимает ограничение: в сиде доступны все 10 000 книг,
поэтому замер того же профиля даёт p95 754 мс при 7,9 МБ — тот же порядок, что и полная выгрузка.
Узкое место — сама модалка «Доступные книги», которой нужен весь доступный фонд; закрывается только
серверной пагинацией доступных экземпляров (отдельная задача), а не заменой эндпоинта.

Профиль в dev-контуре (34 книги) грузит пакет за ~9–15 мс, ошибок и заглушек `[guid]` в названиях нет.

## После пагинации доступных экземпляров (12.12.2026)

Модалка «Доступные книги» в `UserProfile` больше не грузит комнаты и каталог целиком: `GET /api/rooms/available-books`
отдаёт страницу (`pageSize=10`) с поиском, сортировкой и `TotalCount`, фильтр по доступности и исключение уже выданных
названий выполняются в БД.

| Сценарий | Запросов / конкурентность | p50, мс | p95, мс | p99, мс | Ответ |
| --- | --- | ---: | ---: | ---: | ---: |
| available-books (`pageSize=10`) | 100 / 10 | 25,2 | 55,6 | 57,7 | 1,6 КБ |

До правки тот же экран собирался из `GET /api/rooms` и пакетного `POST /api/books/batch`: p95 754 мс при 7,9 МБ.

## После серверной пагинации заявок (14.12.2026)

`Requests` и `MyRequests` больше не держат `PageSize = 200`: поиск, сортировка и страница выполняются
в `GetBorrowRequestsCommand` (`COUNT(*)` + `Skip/Take`), `TotalCount` приходит в ответе. Замер на той же
`libapp_perf` с 20 000 заявок (`seed-perf-requests.sql`).

| Сценарий | Запросов / конкурентность | p50, мс | p95, мс | p99, мс | Ответ |
| --- | --- | ---: | ---: | ---: | ---: |
| requests (`pageSize=25`) | 100 / 10 | 18,5 | 48,2 | 61,1 | 12,3 КБ |
| requests (`pageSize=200`, старое поведение) | 50 / 10 | 32,6 | 50,2 | 55,2 | 98,1 КБ |

Латентность на 20 000 строках почти одинаковая: сортировка по `CreatedAt` пока не покрыта индексом,
и оба варианта сортируют всю таблицу заявок. Выигрыш — в объёме ответа и памяти (в 8 раз меньше),
корректном `TotalCount` и поиске/фильтрах на сервере вместо клиента. Индекс по `CreatedAt` — следующий
шаг, если сценарий станет горячим. `/my` — та же команда с фильтром по `UserId` из токена.

## После проекции выдач читателя (15.12.2026)

`GetUserRoomBooksCommand` больше не поднимает `UserRoomBook` с `Include` и ленивыми навигациями:
книга, комната и признак оплаты штрафа приходят одной `Select`-проекцией (`PenaltyPayments.Any()`
считается в SQL). Штраф по невозвращённой книге по-прежнему рассчитывается на лету.

| Сценарий | Запросов / конкурентность | p50, мс | p95, мс | p99, мс | Ответ |
| --- | --- | ---: | ---: | ---: | ---: |
| user-books (до) | 100 / 10 | 6,8 | 39,4 | 39,7 | 3,3 КБ |
| user-books (после) | 100 / 10 | 9,3 | 12,8–16,1 | 15,1–21,0 | 3,3 КБ |

Три прогона после правки: p95 12,8 / 16,1 / 14,9 мс. Первый прогон сразу после старта API
дал 64,3 мс (холодный JIT), в статистику не берём. Тот же SQL используется в `/my-books`,
`/my-history` и `/api/users/{id}/books`.
