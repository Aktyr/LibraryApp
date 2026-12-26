#!/bin/sh
set -eu

# Автобэкап PostgreSQL: pg_dump в custom-формате, ротация по возрасту и
# проверка восстановлением во временную БД. Запускается сервисом backup
# из docker-compose.yml; для разового запуска задайте BACKUP_ONCE=1.
PGDATABASE="${PGDATABASE:-libapp}"
BACKUP_DIR="${BACKUP_DIR:-/backups}"
BACKUP_INTERVAL_SECONDS="${BACKUP_INTERVAL_SECONDS:-86400}"
BACKUP_RETENTION_DAYS="${BACKUP_RETENTION_DAYS:-14}"
RESTORE_CHECK_DB="${PGDATABASE}_restore_check"

log() {
    printf '%s %s\n' "$(date -u '+%Y-%m-%dT%H:%M:%SZ')" "$*"
}

cleanup_check_db() {
    dropdb --if-exists --maintenance-db=postgres "$RESTORE_CHECK_DB" >/dev/null 2>&1 || true
}

restore_check() {
    dump="$1"

    cleanup_check_db
    if ! createdb --maintenance-db=postgres "$RESTORE_CHECK_DB"; then
        log "ОШИБКА: не удалось создать временную БД ${RESTORE_CHECK_DB}"
        return 1
    fi

    if ! pg_restore --no-owner --no-privileges --exit-on-error \
            --dbname="$RESTORE_CHECK_DB" "$dump"; then
        cleanup_check_db
        log "ОШИБКА: pg_restore не смог развернуть ${dump}"
        return 1
    fi

    if ! source_users=$(psql -d "$PGDATABASE" -tAc 'SELECT count(*) FROM library."User"'); then
        cleanup_check_db
        return 1
    fi
    if ! restored_users=$(psql -d "$RESTORE_CHECK_DB" -tAc 'SELECT count(*) FROM library."User"'); then
        cleanup_check_db
        return 1
    fi

    cleanup_check_db

    if [ "$source_users" != "$restored_users" ]; then
        log "ОШИБКА: после восстановления User ${source_users} -> ${restored_users}"
        return 1
    fi

    log "Проверка восстановления пройдена: User ${restored_users}"
}

run_backup() {
    mkdir -p "$BACKUP_DIR"

    ts="$(date -u '+%Y%m%dT%H%M%SZ')"
    file="${BACKUP_DIR}/${PGDATABASE}_${ts}.dump"
    partial="${file}.partial"

    log "Создаю бэкап ${file}"
    if ! pg_dump --format=custom --compress=6 --no-owner --no-privileges \
            --dbname="$PGDATABASE" --file="$partial"; then
        rm -f "$partial"
        log "ОШИБКА: pg_dump завершился неудачно"
        return 1
    fi
    mv "$partial" "$file"

    if ! restore_check "$file"; then
        # Неудачный дамп не храним, чтобы не маскировать проблему.
        rm -f "$file"
        log "ОШИБКА: проверка восстановления не пройдена, файл удалён"
        return 1
    fi

    find "$BACKUP_DIR" -maxdepth 1 -type f -name "${PGDATABASE}_*.dump" \
        -mtime +"$BACKUP_RETENTION_DAYS" -delete
    log "Бэкап готов: ${file}"
}

if [ "${BACKUP_ONCE:-0}" = "1" ]; then
    run_backup
    exit 0
fi

while true; do
    if ! run_backup; then
        log "Бэкап не выполнен; повтор через ${BACKUP_INTERVAL_SECONDS}s"
    fi
    sleep "$BACKUP_INTERVAL_SECONDS"
done
