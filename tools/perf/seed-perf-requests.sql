-- Наполнение perf-БД заявками на выдачу для замера сценария `requests`.
-- Запускать только в libapp_perf, после seed-perf.sql (нужны пользователи и экземпляры).
-- Скрипт не наполняет таблицу повторно.

\set ON_ERROR_STOP on

DO $$
DECLARE
    db text := current_database();
BEGIN
    IF db <> 'libapp_perf' THEN
        RAISE EXCEPTION 'Refusing to seed %: expected libapp_perf', db;
    END IF;

    IF EXISTS (SELECT 1 FROM library."BorrowRequest") THEN
        RAISE EXCEPTION 'library."BorrowRequest" is not empty, seed skipped';
    END IF;
END $$;

-- 20 000 заявок за ~14 дней. Состояния распределены так, чтобы активные
-- (Pending/Approved) не нарушили частичный уникальный индекс (UserId, RoomBookId):
-- на 20 000 строк каждая пара читатель+экземпляр встречается ровно один раз.
WITH u AS (
    SELECT "Id", row_number() OVER (ORDER BY "Id") AS rn, count(*) OVER () AS c
    FROM library."User"
),
     r AS (
         SELECT "Id", row_number() OVER (ORDER BY "Id") AS rn, count(*) OVER () AS c
         FROM library."RoomBook"
     ),
     g AS (
         SELECT i,
                (ARRAY['Completed','Expired','Rejected','Cancelled','Completed',
                       'Expired','Completed','Approved','Rejected','Pending'])[1 + (i % 10)] AS status
         FROM generate_series(1, 20000) AS i
     )
INSERT INTO library."BorrowRequest"
    ("Id", "UserId", "RoomBookId", "Status", "CreatedAt", "ProcessedAt",
     "ProcessedByUserId", "Comment", "ExpiresAt", "PickedUpAt")
SELECT gen_random_uuid(),
       u."Id",
       r."Id",
       g.status,
       now() - (g.i || ' minutes')::interval,
       CASE WHEN g.status <> 'Pending'
            THEN now() - ((g.i - 60) || ' minutes')::interval END,
       NULL,
       CASE WHEN g.i % 7 = 0 THEN 'Массовый сид: комментарий заявки ' || g.i END,
       CASE WHEN g.status = 'Approved'
                 THEN now() + interval '7 days'
            WHEN g.status IN ('Completed', 'Expired')
                 THEN now() - ((g.i - 60) || ' minutes')::interval END,
       CASE WHEN g.status = 'Completed'
                 THEN now() - ((g.i - 60) || ' minutes')::interval END
FROM g
JOIN u ON u.rn = 1 + (g.i % u.c)
JOIN r ON r.rn = 1 + ((g.i * 7) % r.c);

SELECT count(*) AS borrow_requests FROM library."BorrowRequest";
