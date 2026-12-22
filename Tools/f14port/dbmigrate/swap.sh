#!/bin/sh
# #Cythisiax Added - the database swap. Run on the VM. Defaults to the rehearsal container f14_migtest.
#
#   sh swap.sh build  <dump> <newdb>                        restore a pg_dump -Fc beside the old database and move it
#                                                           to the port schema (no admin log rows, see copy-logs.sh)
#   sh swap.sh rename <livedb> <newdb> <olddb> --yes-rename last step: livedb becomes olddb, newdb becomes livedb
#
# Real swap: PG_CONTAINER=f14_postgres PGADMIN=ss14 sh swap.sh build database.dump ss14_new
#            PG_CONTAINER=f14_postgres PGADMIN=ss14 sh swap.sh rename ss14 ss14_new ss14_old --yes-rename
# port-schema.fixed.sql must sit next to this script (made by fix_ef_script.py).
# After 02 it runs the steps in STEPS, in that order: 06 goes last because it grants access to every table, the
# help tickets included (all safe to run twice), then the row checks. A listed file
# that is missing stops the build before anything is created. STEPS="..." overrides the list, for rehearsals only.
set -eu
. "$(dirname "$0")/common.sh"
SCHEMA_SQL=${SCHEMA_SQL:-$HERE/port-schema.fixed.sql}
JOBS=${JOBS:-2}
MARK="f14-swap: built ok"
STEPS=${STEPS:-"05-profile-scale.sql 07-help-tickets.sql 06-after.sql"}

T=0
step() {
    now=$(date +%s)
    [ "$T" = 0 ] || echo "   took $((now - T))s, $(free_gb) GB free"
    T=$now
    [ -z "${1:-}" ] || { echo "== $1"; need_disk; }
}

# hub schema: functions with owner and rights, tables with row counts
hub_state() {
    psqlc "$1" -Atq <<'EOF'
select 'fn', p.proname, pg_get_userbyid(p.proowner), p.prosecdef, p.proacl, md5(p.prosrc)
  from pg_proc p join pg_namespace n on n.oid = p.pronamespace where n.nspname = 'hub' order by 2, 6;
select 'table', c.relname, pg_get_userbyid(c.relowner), c.relacl,
       (xpath('/row/c/text()', query_to_xml(format('select count(*) as c from hub.%I', c.relname), false, true, '')))[1]::text
  from pg_class c join pg_namespace n on n.oid = c.relnamespace where n.nspname = 'hub' and c.relkind = 'r' order by 2;
EOF
}

build() {
    [ $# = 2 ] || die "usage: swap.sh build <dump> <newdb>"
    DUMP=$1; DB=$2; name_ok "$DB"
    [ -f "$DUMP" ] || die "no dump at $DUMP"
    [ -f "$SCHEMA_SQL" ] || die "no schema script at $SCHEMA_SQL"
    for f in 01-prepare.sql 02-migrate.sql $STEPS 04-check.sql; do
        [ -f "$HERE/$f" ] || die "step file $f is missing from $HERE, nothing was created"
    done
    ! db_exists "$DB" || die "database $DB already exists. This script never drops one, pick another name"
    TMP=/tmp/swap-$DB
    LOG=$(mktemp)
    trap 'docker exec "$PG_CONTAINER" rm -rf "$TMP" >/dev/null 2>&1 || true; rm -f "$LOG"' EXIT
    START=$(date +%s)

    step "roles"
    for r in "$OWNER" hub_owner hub_ro hub_rw codsworth_ro; do
        n=$(psqla -Atqc "select count(*) from pg_roles where rolname='$r'")
        [ "$n" = 1 ] && continue
        [ "$PG_CONTAINER" != f14_postgres ] || die "role $r is missing on live"
        attr=NOLOGIN
        [ "$r" != "$OWNER" ] || attr="NOLOGIN SUPERUSER" # as on live; no password, nobody can log in with it
        psqla -qc "create role $r $attr"
        echo "created role $r ($attr)"
    done

    step "copy dump and scripts into $PG_CONTAINER"
    docker exec "$PG_CONTAINER" mkdir -p "$TMP"
    docker cp -q "$DUMP" "$PG_CONTAINER:$TMP/database.dump"
    for f in 01-prepare.sql 02-migrate.sql 04-check.sql $STEPS; do
        docker exec -i "$PG_CONTAINER" sh -c "cat > $TMP/$f" < "$HERE/$f"
    done
    docker exec -i "$PG_CONTAINER" sh -c "cat > $TMP/port-schema.sql" < "$SCHEMA_SQL"
    docker exec "$PG_CONTAINER" sh -c "pg_restore -l $TMP/database.dump | grep -vE ' TABLE DATA public (admin_log|admin_log_player) ' > $TMP/list"

    step "restore into new database $DB (owners and rights kept, no admin log rows)"
    psqla -qc "create database \"$DB\" owner \"$OWNER\""
    docker exec "$PG_CONTAINER" nice -n 10 pg_restore -U "$PGADMIN" -d "$DB" --exit-on-error -j "$JOBS" -L "$TMP/list" "$TMP/database.dump"
    psqlc "$DB" -qc "analyze"
    HUB_BEFORE=$(hub_state "$DB")

    step "01-prepare"
    psqlc "$DB" -q -v schema_file="$TMP/port-schema.sql" -f "$TMP/01-prepare.sql" > /dev/null

    step "02-migrate"
    psqlc "$DB" -q -f "$TMP/02-migrate.sql" > "$LOG" 2>&1 || { tail -30 "$LOG"; die "02-migrate failed, $DB is left for inspection"; }
    grep -c "copied" "$LOG" | sed 's/^/tables copied: /'

    for f in $STEPS; do
        step "${f%.sql}"
        psqlc "$DB" -q -f "$TMP/$f"
    done

    step "04-check (row counts; admin_rank_flag and admin_flag differ on purpose, 02 steps 4b and 4c)"
    psqlc "$DB" -f "$TMP/04-check.sql" > "$LOG" 2>&1 || { tail -30 "$LOG"; die "04-check failed"; }
    sed 's/^psql:[^ ]* NOTICE: */  /' "$LOG"
    grep -q "foreign keys with orphans: 0" "$LOG" || die "04-check found orphan rows"

    step "help tickets, old vs new"
    n=$(psqlc "$DB" -Atqc "select (to_regclass('public.help_ticket_event') is not null)::int")
    if [ "$n" = 1 ]; then
        n=$(psqlc "$DB" -Atqc "select (select count(*) from f14_archive.help_ticket_event) || ' ' || (select count(*) from public.help_ticket_event)")
        echo "  help_ticket_event old=${n% *} new=${n#* }"
        [ "${n% *}" = "${n#* }" ] || die "help_ticket_event rows differ"
    else
        case " $STEPS " in
            *" 07-help-tickets.sql "*) die "07-help-tickets.sql ran but there is no public.help_ticket_event" ;;
            *) echo "  SKIPPED: 07-help-tickets.sql was left out, help tickets are only in f14_archive" ;;
        esac
    fi

    step "hub schema unchanged"
    [ "$HUB_BEFORE" = "$(hub_state "$DB")" ] || die "the hub schema changed during the move"
    echo "$HUB_BEFORE" | awk -F'|' '{n[$1]++} END {printf "  %d functions, %d tables, same owners, rights and row counts\n", n["fn"], n["table"]}'

    step "analyze"
    psqlc "$DB" -qc "analyze"
    psqla -qc "comment on database \"$DB\" is '$MARK'"
    step ""
    echo "BUILT $DB in $(($(date +%s) - START))s. Nothing was renamed."
}

rename() {
    [ $# = 4 ] && [ "$4" = --yes-rename ] || die "usage: swap.sh rename <livedb> <newdb> <olddb> --yes-rename"
    LIVE=$1; NEW=$2; OLD=$3
    name_ok "$LIVE"; name_ok "$NEW"; name_ok "$OLD"
    db_exists "$LIVE" || die "no database $LIVE"
    db_exists "$NEW" || die "no database $NEW"
    ! db_exists "$OLD" || die "$OLD already exists"
    mark=$(psqla -Atqc "select shobj_description(oid, 'pg_database') from pg_database where datname='$NEW'")
    [ "$mark" = "$MARK" ] || die "$NEW was not built to the end by swap.sh"
    no_game "$LIVE" "$NEW"
    rename_pair "$LIVE" "$OLD" "$NEW" "$LIVE"
    echo "RENAMED on $PG_CONTAINER: $LIVE is the new database, the old one is $OLD. Back: rollback.sh $LIVE $OLD <name for the new one> --yes-rollback"
}

[ $# -ge 1 ] || die "usage: swap.sh build|rename ..."
cmd=$1; shift
case "$cmd" in
    build) build "$@" ;;
    rename) rename "$@" ;;
    *) die "usage: swap.sh build|rename ..." ;;
esac
