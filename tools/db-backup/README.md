# Бэкапы PostgreSQL

Сервис `backup` в `docker-compose.yml` периодически снимает дамп `libapp`:

- `pg_dump --format=custom` в volume `libapp-pgbackups` (`/backups`);
- после каждого дампа выполняется проверка восстановления: дамп
  разворачивается во временную БД `libapp_restore_check`, число строк
  `library."User"` сверяется с рабочей БД, временная БД удаляется;
- если проверка не прошла, дамп удаляется, ошибка остаётся в логе сервиса;
- дампы старше `BACKUP_RETENTION_DAYS` (по умолчанию 14 дней) удаляются.

Интервал задаётся `BACKUP_INTERVAL_SECONDS` (по умолчанию 86400 — раз в сутки).
Для внешнего хранения дампы нужно дополнительно копировать с volume или
снимать снапшот диска: volume защищает от ошибок приложения, но не от потери
хоста.

## Проверка

```bash
docker compose logs -f backup
docker compose exec backup ls -lh /backups
```

Разовый бэкап с проверкой восстановления, не дожидаясь цикла:

```bash
docker compose run --rm -e BACKUP_ONCE=1 backup
```

## Восстановление вручную

Пример восстановления последнего дампа в отдельную БД (`libapp_restore`):

```bash
docker compose exec postgres createdb -U "$POSTGRES_USER" libapp_restore
docker compose exec backup pg_restore --no-owner --no-privileges \
    --dbname=libapp_restore /backups/libapp_<timestamp>.dump
```

Имя файла берётся из `ls -lh /backups`; переменные подключения к PostgreSQL
у сервиса `backup` уже заданы через окружение.
