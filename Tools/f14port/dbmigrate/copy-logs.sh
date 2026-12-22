#!/bin/sh
# #Cythisiax Added - brings the admin logs over after the swap, newest first, in small batches so the running server
# keeps up. Each batch is one transaction that also saves where it got to, so stopping it (Ctrl+C, reboot) loses
# nothing: run the same command again. Only adds rows, to the new database; reads the old one.
#
#   sh copy-logs.sh <olddb> <newdb> --yes-copy
#   PG_CONTAINER=f14_postgres PGADMIN=ss14 nohup sh copy-logs.sh ss14_old ss14 --yes-copy > copy-logs.log 2>&1 &
# BATCH=5000 rows per batch, SLEEP=1 seconds between batches, MAX_BATCHES=0 (0 = until done).
# This one runs while the game server is connected, so it does not refuse for that.
set -eu
. "$(dirname "$0")/common.sh"
BATCH=${BATCH:-5000}
SLEEP=${SLEEP:-1}
MAX_BATCHES=${MAX_BATCHES:-0}

[ $# = 3 ] && [ "$3" = --yes-copy ] || die "usage: copy-logs.sh <olddb> <newdb> --yes-copy"
OLD=$1; NEW=$2
name_ok "$OLD"; name_ok "$NEW"
[ "$OLD" != "$NEW" ] || die "old and new are the same database"
db_exists "$OLD" || die "no database $OLD"
db_exists "$NEW" || die "no database $NEW"
n=$(psqlc "$NEW" -Atqc "select count(*) from information_schema.schemata where schema_name='f14_archive'")
[ "$n" = 1 ] || die "$NEW is not a moved database"

TMP=/tmp/copylogs-$NEW
docker exec "$PG_CONTAINER" mkdir -p "$TMP"
trap 'docker exec "$PG_CONTAINER" rm -rf "$TMP" >/dev/null 2>&1 || true' EXIT
trap 'exit 130' INT TERM

psqlc "$NEW" -q <<'EOF'
SET client_min_messages = warning;
CREATE SCHEMA IF NOT EXISTS f14_copy;
CREATE TABLE IF NOT EXISTS f14_copy.admin_log_progress (
    one boolean PRIMARY KEY DEFAULT true CHECK (one),
    round_id integer NOT NULL, admin_log_id integer NOT NULL,
    copied bigint NOT NULL DEFAULT 0, done boolean NOT NULL DEFAULT false);
INSERT INTO f14_copy.admin_log_progress (round_id, admin_log_id) VALUES (2147483647, 2147483647) ON CONFLICT DO NOTHING;
EOF

COLS="admin_log_id, round_id, type, date, message, json, impact"
batches=0
start=$(date +%s)
while :; do
    state=$(psqlc "$NEW" -Atqc "select round_id, admin_log_id, copied, done::int from f14_copy.admin_log_progress")
    IFS='|' read -r r l copied done <<EOF
$state
EOF
    [ "$done" = 0 ] || { echo "done: all admin logs are copied ($copied rows)"; break; }
    [ "$MAX_BATCHES" = 0 ] || [ "$batches" -lt "$MAX_BATCHES" ] || { echo "stopped after $batches batches ($copied rows so far), run again to go on"; break; }
    need_disk

    PICK="select $COLS from public.admin_log where (round_id, admin_log_id) < ($r, $l) order by round_id desc, admin_log_id desc limit $BATCH"
    # straight to files, never through a pipe: a failed read must stop the script, not look like the last short batch
    psqlc "$OLD" -q -o "$TMP/log" -c "copy ($PICK) to stdout" < /dev/null
    psqlc "$OLD" -q -o "$TMP/player" -c "copy (select p.player_user_id, p.log_id, p.round_id from public.admin_log_player p join ($PICK) b on b.round_id = p.round_id and b.admin_log_id = p.log_id) to stdout" < /dev/null
    psqlc "$NEW" -q <<EOF
BEGIN;
SET LOCAL synchronous_commit = off;
CREATE TEMP TABLE b (LIKE public.admin_log) ON COMMIT DROP;
CREATE TEMP TABLE bp (LIKE public.admin_log_player) ON COMMIT DROP;
\copy b ($COLS) from '$TMP/log'
\copy bp (player_user_id, log_id, round_id) from '$TMP/player'
INSERT INTO public.admin_log ($COLS) SELECT $COLS FROM b WHERE EXISTS (SELECT 1 FROM public.round x WHERE x.round_id = b.round_id) ON CONFLICT DO NOTHING;
INSERT INTO public.admin_log_player (player_user_id, log_id, round_id)
    SELECT player_user_id, log_id, round_id FROM bp
    WHERE EXISTS (SELECT 1 FROM public.player x WHERE x.user_id = bp.player_user_id)
      AND EXISTS (SELECT 1 FROM public.admin_log a WHERE a.round_id = bp.round_id AND a.admin_log_id = bp.log_id)
    ON CONFLICT DO NOTHING;
UPDATE f14_copy.admin_log_progress SET copied = copied + (SELECT count(*) FROM b), done = (SELECT count(*) FROM b) < $BATCH;
UPDATE f14_copy.admin_log_progress p SET round_id = m.round_id, admin_log_id = m.admin_log_id
    FROM (SELECT round_id, admin_log_id FROM b ORDER BY round_id, admin_log_id LIMIT 1) m;
COMMIT;
EOF
    batches=$((batches + 1))
    [ $((batches % 20)) != 0 ] || echo "$batches batches, down to round $r, $(($(date +%s) - start))s, $(free_gb) GB free"
    sleep "$SLEEP"
done
echo "$batches batches in $(($(date +%s) - start))s"
