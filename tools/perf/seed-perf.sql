-- Synthetic data for the performance baseline in an isolated libapp_perf database.
--
-- Prerequisites:
--   * schema is created by the API migrations;
--   * a user perf-admin@library.local already exists (see tools/perf/README.md).
-- The script refuses to run anywhere else and refuses to seed twice.
\set ON_ERROR_STOP on

DO $$
BEGIN
    IF current_database() <> 'libapp_perf' THEN
        RAISE EXCEPTION 'Refusing to seed: expected libapp_perf, got %', current_database();
    END IF;
    IF NOT EXISTS (SELECT 1 FROM library."User" WHERE "Email" = 'perf-admin@library.local') THEN
        RAISE EXCEPTION 'Create perf-admin@library.local before seeding';
    END IF;
    IF (SELECT count(*) FROM library."Book") > 0 THEN
        RAISE EXCEPTION 'Perf DB already contains books; refusing to seed twice';
    END IF;
    IF (SELECT count(*) FROM library."User" WHERE "Email" <> 'perf-admin@library.local') > 0 THEN
        RAISE EXCEPTION 'Perf DB already contains users; refusing to seed twice';
    END IF;
END $$;

-- 5 rooms
INSERT INTO library."Room" ("Id", "Name")
SELECT gen_random_uuid(), 'Perf room ' || g
FROM generate_series(1, 5) g;

-- 10 000 books
INSERT INTO library."Book" ("Id", "Title", "Author", "Year", "Publisher", "Genre", "IsDiscarded", "Description")
SELECT gen_random_uuid(),
       'Perf book ' || g,
       'Author ' || ((g % 500) + 1),
       1950 + (g % 76),
       'Publisher ' || ((g % 40) + 1),
       (ARRAY['Роман', 'Детектив', 'Фантастика', 'История', 'Поэзия', 'Наука'])[1 + (g % 6)],
       false,
       repeat('Описание книги. ', 5)
FROM generate_series(1, 10000) g;

-- 20 000 physical copies: every book is available in two rooms
WITH rooms AS (
    SELECT "Id", row_number() OVER (ORDER BY "Id") AS rn FROM library."Room"
), books AS (
    SELECT "Id", row_number() OVER (ORDER BY "Id") AS rn FROM library."Book"
)
INSERT INTO library."RoomBook" ("Id", "BookCount", "BorrowedCount", "RoomId", "BookId", "ReservedCount")
SELECT gen_random_uuid(), 5, 0, rooms."Id", books."Id", 0
FROM books JOIN rooms ON rooms.rn = 1 + (books.rn % 5)
UNION ALL
SELECT gen_random_uuid(), 5, 0, rooms."Id", books."Id", 0
FROM books JOIN rooms ON rooms.rn = 1 + ((books.rn + 1) % 5);

-- 5 000 readers; reuse the admin's real BCrypt hash so the rows are structurally valid
INSERT INTO library."User" (
    "Id", "LastName", "FirstName", "MiddleName", "ContactInfo", "Email",
    "PasswordHash", "Role", "DeletedAt", "IsDeleted", "SubscriptionStatus", "DeletedByUserId")
SELECT gen_random_uuid(),
       'Фамилия ' || g,
       'Имя ' || g,
       '',
       'perf' || g || '@test.local',
       'perf' || g || '@test.local',
       (SELECT "PasswordHash" FROM library."User" WHERE "Email" = 'perf-admin@library.local'),
       'Reader',
       NULL,
       false,
       'Active',
       NULL
FROM generate_series(1, 5000) g;

-- 50 000 borrows: ~20% active, the rest returned within the last two years
WITH users AS (
    SELECT array_agg("Id") AS ids FROM library."User" WHERE "Role" = 'Reader'
), copies AS (
    SELECT array_agg("Id") AS ids FROM library."RoomBook"
)
INSERT INTO library."UserRoomBook" (
    "Id", "BorrowDate", "Deadline", "ReturnDate", "Penalty", "UserId", "RoomBookId", "TotalExtendedDays")
SELECT gen_random_uuid(),
       borrowed,
       borrowed + interval '30 days',
       CASE WHEN g % 5 = 0 THEN NULL ELSE borrowed + make_interval(days => 1 + (g % 45)) END,
       0,
       (SELECT ids FROM users)[1 + ((g * 13) % 5000)],
       (SELECT ids FROM copies)[1 + ((g * 17) % 20000)],
       0
FROM generate_series(1, 50000) g
CROSS JOIN LATERAL (
    SELECT now()
        - make_interval(days => (g * 37) % 730)
        - make_interval(mins => (g * 7) % 1440) AS borrowed
) t;

-- 100 000 audit records for the last year
WITH users AS (
    SELECT array_agg("Id") AS ids FROM library."User" WHERE "Role" = 'Reader'
)
INSERT INTO library."AuditLog" (
    "Id", "Timestamp", "UserId", "UserName", "ActionType", "EntityType", "EntityId", "Details")
SELECT gen_random_uuid(),
       now()
           - make_interval(days => (g * 29) % 365)
           - make_interval(mins => (g * 11) % 1440),
       (SELECT ids FROM users)[1 + ((g * 13) % 5000)],
       'Perf user ' || (1 + ((g * 13) % 5000)),
       (ARRAY['Create', 'Update', 'Delete', 'Restore', 'Login', 'Borrow', 'Return', 'Register',
              'Discard', 'UndoDiscard', 'Anonymize', 'ApproveBorrowRequest', 'RejectBorrowRequest',
              'PayPenalty', 'PenaltyAccrued'])[1 + (g % 15)],
       (ARRAY['Room', 'Book', 'User', 'BorrowRequest', 'UserRoomBook'])[1 + (g % 5)],
       gen_random_uuid(),
       'Perf audit entry ' || g || '. ' || repeat('Детали операции. ', 4)
FROM generate_series(1, 100000) g;

ANALYZE library."Book";
ANALYZE library."RoomBook";
ANALYZE library."User";
ANALYZE library."UserRoomBook";
ANALYZE library."AuditLog";

SELECT
    (SELECT count(*) FROM library."Book")         AS books,
    (SELECT count(*) FROM library."RoomBook")     AS copies,
    (SELECT count(*) FROM library."User")         AS users,
    (SELECT count(*) FROM library."UserRoomBook") AS borrows,
    (SELECT count(*) FROM library."AuditLog")     AS audit;
