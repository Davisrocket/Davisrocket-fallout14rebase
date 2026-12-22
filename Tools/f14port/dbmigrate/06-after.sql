-- #Cythisiax Added - runs after 02-migrate.sql: what the move to the port schema leaves behind. Safe to run twice.
-- Run as the game's database user (on live: ss14), inside the moved database:
--   psql -v ON_ERROR_STOP=1 -f 06-after.sql
--
-- The website hub (ucp.fallout14.com) stays offline at the swap, so nothing here grants anything to hub_ro,
-- hub_rw or hub_owner. The hub schema and its data move over untouched. To bring the hub back, run its ported SQL
-- (E:\fallout14\hub-test-rebase\sql\rebase_hub.sql) after this file and give its roles their grants on the new tables.
-- CONNECT: the game, Codsworth and SS14.Admin all log in as ss14. Live has no other CONNECT grant outside the hub.
\set ON_ERROR_STOP on

BEGIN;

-- 1. The 100k bottlecap limit, as live has it. It stayed behind on f14_archive.character_currency.
CREATE OR REPLACE FUNCTION public.clamp_bottlecaps()
 RETURNS trigger
 LANGUAGE plpgsql
AS $function$
BEGIN
  -- #Cythisiax Added - any save over 100k caps just gets knocked down to 100k
  IF NEW.bottlecaps > 100000 THEN NEW.bottlecaps := 100000; END IF;
  RETURN NEW;
END; $function$;

CREATE OR REPLACE TRIGGER trg_clamp_bottlecaps BEFORE INSERT OR UPDATE ON public.character_currency
    FOR EACH ROW EXECUTE FUNCTION public.clamp_bottlecaps();

-- 2. Codsworth's read-only role (log search). Same rule as codsworth/logbot.py: every column except addresses,
--    hardware ids, passwords and tokens.
DO $$
DECLARE
    t record;
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'codsworth_ro') THEN
        CREATE ROLE codsworth_ro NOLOGIN;
    END IF;
    GRANT USAGE ON SCHEMA public TO codsworth_ro;
    FOR t IN
        SELECT table_name, string_agg(quote_ident(column_name), ', ' ORDER BY ordinal_position) AS cols
        FROM information_schema.columns
        WHERE table_schema = 'public' AND column_name !~* 'address|hwid|password|token'
        GROUP BY table_name
    LOOP
        EXECUTE format('GRANT SELECT (%s) ON public.%I TO codsworth_ro', t.cols, t.table_name);
    END LOOP;
END $$;

-- 3. A hub function owned by a superuser and callable by anyone else would hand out superuser rights (that is what
--    a restore with --no-owner produces). Stop if there is one.
DO $$
DECLARE
    bad text;
BEGIN
    SELECT string_agg(p.proname, ', ') INTO bad
    FROM pg_proc p
    JOIN pg_namespace n ON n.oid = p.pronamespace
    JOIN pg_roles o ON o.oid = p.proowner
    WHERE n.nspname = 'hub' AND o.rolsuper
      AND EXISTS (SELECT 1 FROM aclexplode(coalesce(p.proacl, acldefault('f', p.proowner))) a
                  WHERE a.grantee <> p.proowner AND a.privilege_type = 'EXECUTE');
    IF bad IS NOT NULL THEN
        RAISE EXCEPTION 'hub functions owned by a superuser and callable by others: %', bad;
    END IF;
END $$;

COMMIT;
