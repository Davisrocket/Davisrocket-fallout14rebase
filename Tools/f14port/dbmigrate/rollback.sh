#!/bin/sh
# #Cythisiax Added - undoes swap.sh rename: the new database is set aside, the old one gets its name back.
# Nothing is dropped. Everything players did on the new database stays in <failedname> and is not in the old one.
#
#   sh rollback.sh <livedb> <olddb> <failedname> --yes-rollback
#   PG_CONTAINER=f14_postgres PGADMIN=ss14 sh rollback.sh ss14 ss14_old ss14_failed --yes-rollback
set -eu
. "$(dirname "$0")/common.sh"

[ $# = 4 ] && [ "$4" = --yes-rollback ] || die "usage: rollback.sh <livedb> <olddb> <failedname> --yes-rollback"
LIVE=$1; OLD=$2; FAILED=$3
name_ok "$LIVE"; name_ok "$OLD"; name_ok "$FAILED"
db_exists "$LIVE" || die "no database $LIVE"
db_exists "$OLD" || die "no database $OLD"
! db_exists "$FAILED" || die "$FAILED already exists"
no_game "$LIVE" "$OLD"
rename_pair "$LIVE" "$FAILED" "$OLD" "$LIVE"
echo "ROLLED BACK on $PG_CONTAINER: $LIVE is the old database again, the new one is $FAILED."
