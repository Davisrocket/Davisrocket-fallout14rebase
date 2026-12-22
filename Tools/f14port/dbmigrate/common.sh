# #Cythisiax Added - shared by swap.sh, rollback.sh and copy-logs.sh. No script here ever drops a database.
# Everything defaults to the rehearsal container. For the real swap, say so on the command line:
#   PG_CONTAINER=f14_postgres PGADMIN=ss14 sh swap.sh ...
PG_CONTAINER=${PG_CONTAINER:-f14_migtest}
PGADMIN=${PGADMIN:-postgres}          # superuser psql logs in as
OWNER=${OWNER:-ss14}                  # game database user, owns the new database and its tables
GAME_CONTAINER=${GAME_CONTAINER:-f14_watchdog}
MIN_FREE_GB=${MIN_FREE_GB:-15}
DISK_PATH=${DISK_PATH:-/opt}
HERE=$(cd "$(dirname "$0")" && pwd)

die() { echo "ERROR: $*" >&2; exit 1; }

name_ok() {
    case "$1" in ''|*[!a-z0-9_]*) die "bad database name '$1' (a-z, 0-9, _)";; esac
}

# psqlc <db> [psql args]; objects made this way belong to $OWNER
psqlc() {
    _db=$1; shift
    docker exec -i -e PGOPTIONS="-c role=$OWNER" "$PG_CONTAINER" psql -X -v ON_ERROR_STOP=1 -U "$PGADMIN" -d "$_db" "$@"
}

# same without the role switch, for server-wide things
psqla() {
    docker exec -i "$PG_CONTAINER" psql -X -v ON_ERROR_STOP=1 -U "$PGADMIN" -d postgres "$@"
}

db_exists() {
    _n=$(psqla -Atqc "select count(*) from pg_database where datname='$1'") || die "cannot reach $PG_CONTAINER"
    [ "$_n" = 1 ]
}

free_gb() { df -BG --output=avail "$DISK_PATH" | tail -1 | tr -dc 0-9; }

need_disk() {
    [ "$(free_gb)" -ge "$MIN_FREE_GB" ] || die "only $(free_gb) GB free, stopping (limit $MIN_FREE_GB GB)"
}

# refuse while anything is connected to any of these databases, and on live while the game server runs
no_game() {
    for _d in "$@"; do
        _n=$(psqla -Atqc "select count(*) from pg_stat_activity where datname='$_d' and backend_type='client backend'") || die "cannot check connections"
        [ "$_n" = 0 ] || die "$_n connection(s) open on $_d: stop the game server, Codsworth, SS14.Admin, the hub and the backup first"
    done
    if [ "$PG_CONTAINER" = f14_postgres ]; then
        [ "$(docker inspect -f '{{.State.Running}}' "$GAME_CONTAINER")" = false ] || die "$GAME_CONTAINER is running"
    fi
}

# both renames happen or neither does
rename_pair() {
    psqla -q <<EOF
BEGIN;
ALTER DATABASE "$1" RENAME TO "$2";
ALTER DATABASE "$3" RENAME TO "$4";
COMMIT;
EOF
}
