-- F14 live database -> Wizden port schema, data copy.
--
-- Run inside ONE database that holds:
--   schema f14old : the live Fallout14 (Einstein Engines based) database, restored from a dump and renamed from public
--   schema public : the empty port schema (all port migrations applied, see 01-prepare.sh)
-- psql -v ON_ERROR_STOP=1 -f 02-migrate.sql
--
-- Everything runs in one transaction: any error rolls the whole copy back.

\set ON_ERROR_STOP on
\timing on

BEGIN;

-- Foreign keys and triggers are not checked while copying (tables go in any order, the selected-character
-- FK is cyclic). 04-check.sql looks for orphans afterwards.
SET LOCAL session_replication_role = replica;

-- 1. Every table the port and the live database share: copy the columns both sides have.
--    Columns only the port has take their defaults (admin.deadminned/suspended, preference.construction_favorites,
--    profile.organ_markings). Columns only the live database has are dropped (EE profile fields: clothing, backpack,
--    height, width, custom_specie_name, display_pronouns, cyborg_name, station_ai_name, bark_voice,
--    speech_verb_preference, custom_base_layers; preference.anonymous_round_end_report). They stay in the archive.
DO $$
DECLARE
    t record;
    cols text;
    n bigint;
BEGIN
    FOR t IN
        SELECT nt.table_name
        FROM information_schema.tables nt
        WHERE nt.table_schema = 'public'
          AND nt.table_type = 'BASE TABLE'
          AND nt.table_name <> '__EFMigrationsHistory'
          AND EXISTS (SELECT 1 FROM information_schema.tables ot
                      WHERE ot.table_schema = 'f14old' AND ot.table_name = nt.table_name)
        ORDER BY nt.table_name
    LOOP
        SELECT string_agg(quote_ident(c.column_name), ', ' ORDER BY c.ordinal_position)
        INTO cols
        FROM information_schema.columns c
        WHERE c.table_schema = 'public'
          AND c.table_name = t.table_name
          AND c.is_generated = 'NEVER'
          AND coalesce(c.identity_generation, 'BY DEFAULT') = 'BY DEFAULT'
          AND EXISTS (SELECT 1 FROM information_schema.columns oc
                      WHERE oc.table_schema = 'f14old' AND oc.table_name = c.table_name AND oc.column_name = c.column_name);

        -- The port schema is fresh, but a Wizden migration seeds server id 0 'unknown'; the live table has it too.
        EXECUTE format('DELETE FROM public.%I', t.table_name);
        EXECUTE format('INSERT INTO public.%I (%s) SELECT %s FROM f14old.%I', t.table_name, cols, cols, t.table_name);
        GET DIAGNOSTICS n = ROW_COUNT;
        RAISE NOTICE 'copied % rows into %', n, t.table_name;
    END LOOP;
END $$;

-- 2. Bans: the live database still has the pre-refactor tables (server_ban, server_role_ban, server_unban,
--    server_role_unban). This is Wizden's own BanRefactor data migration (20260120200503_BanRefactor.cs),
--    reading from f14old. BanType: Server = 0, Role = 1.
INSERT INTO ban (ban_id, type, playtime_at_note, ban_time, expiration_time, reason, severity, banning_admin, last_edited_by_id, last_edited_at, exempt_flags, auto_delete, hidden)
SELECT server_ban_id, 0, playtime_at_note, ban_time, expiration_time, reason, severity, banning_admin, last_edited_by_id, last_edited_at, exempt_flags, auto_delete, hidden
FROM f14old.server_ban;

SELECT setval('ban_ban_id_seq', (SELECT coalesce(MAX(ban_id), 1) FROM ban));

INSERT INTO ban_player (user_id, ban_id)
SELECT player_user_id, server_ban_id FROM f14old.server_ban WHERE player_user_id IS NOT NULL;

INSERT INTO ban_address (address, ban_id)
SELECT address, server_ban_id FROM f14old.server_ban WHERE address IS NOT NULL;

INSERT INTO ban_hwid (hwid, hwid_type, ban_id)
SELECT hwid, hwid_type, server_ban_id FROM f14old.server_ban WHERE hwid IS NOT NULL;

INSERT INTO unban (ban_id, unbanning_admin, unban_time)
SELECT ban_id, unbanning_admin, unban_time FROM f14old.server_unban;

INSERT INTO ban_round (round_id, ban_id)
SELECT round_id, server_ban_id FROM f14old.server_ban WHERE round_id IS NOT NULL;

-- Role bans: merged the way Wizden merges them (same player/address/hwid/reason/time/admin -> one ban, many roles).
CREATE TEMPORARY TABLE _role_ban_import_merge_map (merge_id INTEGER, server_role_ban_id INTEGER UNIQUE) ON COMMIT DROP;
CREATE TEMPORARY TABLE _role_ban_import_id_map (ban_id INTEGER UNIQUE, merge_id INTEGER UNIQUE) ON COMMIT DROP;

INSERT INTO _role_ban_import_merge_map
SELECT
    (
        SELECT sub.server_role_ban_id
        FROM f14old.server_role_ban AS sub
        LEFT JOIN f14old.server_role_unban AS sub_unban ON sub_unban.ban_id = sub.server_role_ban_id
        WHERE main.reason IS NOT DISTINCT FROM sub.reason
          AND main.player_user_id IS NOT DISTINCT FROM sub.player_user_id
          AND main.address IS NOT DISTINCT FROM sub.address
          AND main.hwid IS NOT DISTINCT FROM sub.hwid
          AND main.hwid_type IS NOT DISTINCT FROM sub.hwid_type
          AND date_trunc('second', main.ban_time, 'utc') = date_trunc('second', sub.ban_time, 'utc')
          AND (
              (main.expiration_time IS NULL) = (sub.expiration_time IS NULL)
              OR date_trunc('minute', main.expiration_time, 'utc') = date_trunc('minute', sub.expiration_time, 'utc')
          )
          AND main.round_id IS NOT DISTINCT FROM sub.round_id
          AND main.severity IS NOT DISTINCT FROM sub.severity
          AND main.hidden IS NOT DISTINCT FROM sub.hidden
          AND main.banning_admin IS NOT DISTINCT FROM sub.banning_admin
          AND (sub_unban.ban_id IS NULL) = (main_unban.ban_id IS NULL)
        ORDER BY sub.server_role_ban_id ASC
        LIMIT 1
    ), main.server_role_ban_id
FROM f14old.server_role_ban AS main
LEFT JOIN f14old.server_role_unban AS main_unban ON main_unban.ban_id = main.server_role_ban_id;

INSERT INTO _role_ban_import_id_map
SELECT DISTINCT ON (merge_id) nextval('ban_ban_id_seq'), merge_id
FROM _role_ban_import_merge_map;

INSERT INTO ban (ban_id, type, playtime_at_note, ban_time, expiration_time, reason, severity, banning_admin, last_edited_by_id, last_edited_at, exempt_flags, auto_delete, hidden)
SELECT im.ban_id, 1, playtime_at_note, ban_time, expiration_time, reason, severity, banning_admin, last_edited_by_id, last_edited_at, 0, FALSE, hidden
FROM _role_ban_import_id_map im
INNER JOIN _role_ban_import_merge_map mm ON im.merge_id = mm.merge_id
INNER JOIN f14old.server_role_ban srb ON srb.server_role_ban_id = im.merge_id
WHERE mm.merge_id = mm.server_role_ban_id;

INSERT INTO ban_player (user_id, ban_id)
SELECT player_user_id, im.ban_id
FROM _role_ban_import_id_map im
INNER JOIN _role_ban_import_merge_map mm ON im.merge_id = mm.merge_id
INNER JOIN f14old.server_role_ban srb ON srb.server_role_ban_id = im.merge_id
WHERE mm.merge_id = mm.server_role_ban_id AND player_user_id IS NOT NULL;

INSERT INTO ban_address (address, ban_id)
SELECT address, im.ban_id
FROM _role_ban_import_id_map im
INNER JOIN _role_ban_import_merge_map mm ON im.merge_id = mm.merge_id
INNER JOIN f14old.server_role_ban srb ON srb.server_role_ban_id = im.merge_id
WHERE mm.merge_id = mm.server_role_ban_id AND address IS NOT NULL;

INSERT INTO ban_hwid (hwid, hwid_type, ban_id)
SELECT hwid, hwid_type, im.ban_id
FROM _role_ban_import_id_map im
INNER JOIN _role_ban_import_merge_map mm ON im.merge_id = mm.merge_id
INNER JOIN f14old.server_role_ban srb ON srb.server_role_ban_id = im.merge_id
WHERE mm.merge_id = mm.server_role_ban_id AND hwid IS NOT NULL;

INSERT INTO ban_role (role_type, role_id, ban_id)
SELECT split_part(role_id, ':', 1), split_part(role_id, ':', 2), im.ban_id
FROM _role_ban_import_id_map im
INNER JOIN _role_ban_import_merge_map mm ON im.merge_id = mm.merge_id
INNER JOIN f14old.server_role_ban srb ON srb.server_role_ban_id = mm.server_role_ban_id
ON CONFLICT DO NOTHING;

INSERT INTO unban (ban_id, unbanning_admin, unban_time)
SELECT im.ban_id, unbanning_admin, unban_time
FROM f14old.server_role_unban sru
INNER JOIN _role_ban_import_id_map im ON im.merge_id = sru.ban_id;

INSERT INTO ban_round (round_id, ban_id)
SELECT round_id, im.ban_id
FROM _role_ban_import_id_map im
INNER JOIN _role_ban_import_merge_map mm ON im.merge_id = mm.merge_id
INNER JOIN f14old.server_role_ban srb ON srb.server_role_ban_id = im.merge_id
WHERE mm.merge_id = mm.server_role_ban_id AND round_id IS NOT NULL;

-- 3. Tables other Fallout14 services write straight into the game database (not EF tables). Moved over as they are,
--    with their own sequences and indexes.
ALTER TABLE f14old.f14_faction_reps SET SCHEMA public;
ALTER TABLE f14old.f14_whitelist_requests SET SCHEMA public;
ALTER TABLE f14old.f14_whitelist_audit SET SCHEMA public;

-- #Cythisiax Added - 3b. Height and weight sliders. The fork kept them on its profile row, the port keeps them in its
--    own f14_profile_scale table. Profile ids are copied unchanged above, so each row lands on the same character.
--    A value outside the species' range is pulled into it by the server when the character spawns.
INSERT INTO f14_profile_scale (profile_id, height, width)
SELECT o.profile_id, o.height, o.width
FROM f14old.profile o
JOIN profile p ON p.profile_id = o.profile_id
WHERE o.height > 0 AND o.width > 0 AND o.height <> 'NaN' AND o.width <> 'NaN';

-- 4. Identity and serial sequences: continue after the copied ids.
DO $$
DECLARE
    c record;
    seq text;
    mx bigint;
BEGIN
    FOR c IN
        SELECT table_name, column_name
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND (identity_generation IS NOT NULL OR column_default LIKE 'nextval(%')
    LOOP
        seq := pg_get_serial_sequence(format('public.%I', c.table_name), c.column_name);
        IF seq IS NULL THEN
            CONTINUE;
        END IF;
        EXECUTE format('SELECT max(%I) FROM public.%I', c.column_name, c.table_name) INTO mx;
        IF mx IS NULL OR mx < 1 THEN  -- server holds only id 0 ("unknown")
            PERFORM setval(seq, 1, false);
        ELSE
            PERFORM setval(seq, mx, true);
        END IF;
    END LOOP;
END $$;

-- 4b. Admin flags. Wizden throws "Invalid admin flag name" on any flag it doesn't define, which breaks the
--     permissions panel. The fork had two more: MENTORHELP (already unused in the fork) and WHITELIST (every
--     rank holding it also has BAN, which is what Wizden's whitelist commands check). Drop every name Wizden
--     doesn't know, from ranks and from per-admin flags. The rows stay in f14old.
--     Keep this list in step with Content.Shared/Administration/AdminFlags.cs.
DELETE FROM admin_rank_flag WHERE flag NOT IN ('ADMIN', 'ADMINWHO', 'ADMINCHAT', 'ADMINHELP', 'BAN', 'DEBUG', 'EDITNOTES', 'FUN', 'HOST', 'LOGS', 'MAPPING', 'MASSBAN', 'MODERATOR', 'NAMECOLOR', 'PERMISSIONS', 'PII', 'QUERY', 'ROUND', 'SERVER', 'SPAWN', 'STEALTH', 'VAREDIT', 'VIEWNOTES');
DELETE FROM admin_flag WHERE flag NOT IN ('ADMIN', 'ADMINWHO', 'ADMINCHAT', 'ADMINHELP', 'BAN', 'DEBUG', 'EDITNOTES', 'FUN', 'HOST', 'LOGS', 'MAPPING', 'MASSBAN', 'MODERATOR', 'NAMECOLOR', 'PERMISSIONS', 'PII', 'QUERY', 'ROUND', 'SERVER', 'SPAWN', 'STEALTH', 'VAREDIT', 'VIEWNOTES');

-- 4c. Wizden moved some commands off ADMIN, onto flags no live rank has: MODERATOR (respawn, kick, announce, dsay,
--     playtime), ADMINWHO (adminwho) and NAMECOLOR (setadminooc). In the fork they all only needed ADMIN, so every
--     rank and admin with ADMIN gets the three new flags and keeps the powers it has on live.
INSERT INTO admin_rank_flag (flag, admin_rank_id)
SELECT n.flag, a.admin_rank_id FROM admin_rank_flag a CROSS JOIN (VALUES ('MODERATOR'), ('ADMINWHO'), ('NAMECOLOR')) n(flag)
WHERE a.flag = 'ADMIN' AND NOT EXISTS (SELECT 1 FROM admin_rank_flag x WHERE x.admin_rank_id = a.admin_rank_id AND x.flag = n.flag);
INSERT INTO admin_flag (flag, negative, admin_id)
SELECT n.flag, a.negative, a.admin_id FROM admin_flag a CROSS JOIN (VALUES ('MODERATOR'), ('ADMINWHO'), ('NAMECOLOR')) n(flag)
WHERE a.flag = 'ADMIN' AND NOT EXISTS (SELECT 1 FROM admin_flag x WHERE x.admin_id = a.admin_id AND x.flag = n.flag);

-- 5. What the live database had that the port does not use stays in schema f14_archive (loadouts, help tickets,
--    market listings and history, supporters, the old SPECIAL table, the old ban tables, the EE profile columns).
ALTER SCHEMA f14old RENAME TO f14_archive;

COMMIT;
