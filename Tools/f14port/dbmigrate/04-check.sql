-- Checks after 02-migrate.sql: row counts against the archive, and orphans for every foreign key
-- (the copy ran with foreign keys off). psql -f 04-check.sql

\pset footer off

-- Row counts: port table vs the same table in the archive (the live data).
DO $$
DECLARE
    t record;
    a bigint;
    b bigint;
BEGIN
    FOR t IN
        SELECT table_name FROM information_schema.tables
        WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
        ORDER BY table_name
    LOOP
        EXECUTE format('SELECT count(*) FROM public.%I', t.table_name) INTO b;
        IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'f14_archive' AND table_name = t.table_name) THEN
            EXECUTE format('SELECT count(*) FROM f14_archive.%I', t.table_name) INTO a;
            RAISE NOTICE '% live=% port=% %', rpad(t.table_name, 32), a, b, CASE WHEN a = b THEN 'ok' ELSE 'DIFF' END;
        ELSE
            RAISE NOTICE '% port=% (new table)', rpad(t.table_name, 32), b;
        END IF;
    END LOOP;
END $$;

-- Orphans: rows whose foreign key points at nothing.
DO $$
DECLARE
    fk record;
    cond text;
    n bigint;
    bad int := 0;
BEGIN
    FOR fk IN
        SELECT con.conname,
               src.relname AS src_table,
               dst.relname AS dst_table,
               array_agg(sa.attname ORDER BY k.ord) AS src_cols,
               array_agg(da.attname ORDER BY k.ord) AS dst_cols
        FROM pg_constraint con
        JOIN pg_class src ON src.oid = con.conrelid
        JOIN pg_class dst ON dst.oid = con.confrelid
        JOIN pg_namespace ns ON ns.oid = src.relnamespace
        CROSS JOIN LATERAL unnest(con.conkey, con.confkey) WITH ORDINALITY AS k(src_att, dst_att, ord)
        JOIN pg_attribute sa ON sa.attrelid = con.conrelid AND sa.attnum = k.src_att
        JOIN pg_attribute da ON da.attrelid = con.confrelid AND da.attnum = k.dst_att
        WHERE con.contype = 'f' AND ns.nspname = 'public'
        GROUP BY con.conname, src.relname, dst.relname
    LOOP
        SELECT string_agg(format('s.%I = d.%I', fk.src_cols[i], fk.dst_cols[i]), ' AND ')
        INTO cond
        FROM generate_subscripts(fk.src_cols, 1) AS i;

        EXECUTE format(
            'SELECT count(*) FROM public.%I s WHERE %s AND NOT EXISTS (SELECT 1 FROM public.%I d WHERE %s)',
            fk.src_table,
            (SELECT string_agg(format('s.%I IS NOT NULL', c), ' AND ') FROM unnest(fk.src_cols) AS c),
            fk.dst_table, cond)
        INTO n;

        IF n > 0 THEN
            bad := bad + 1;
            RAISE WARNING 'ORPHANS % rows in % (%): no % row', n, fk.src_table, fk.conname, fk.dst_table;
        END IF;
    END LOOP;
    RAISE NOTICE 'foreign keys with orphans: %', bad;
END $$;

-- Ban refactor result.
SELECT type, count(*) FROM ban GROUP BY type ORDER BY type;
SELECT count(*) AS role_ban_roles FROM ban_role;

-- Admin flags Wizden doesn't define (should be none: they break the permissions panel).
SELECT 'rank' AS src, flag, count(*) FROM admin_rank_flag WHERE flag NOT IN ('ADMIN', 'ADMINWHO', 'ADMINCHAT', 'ADMINHELP', 'BAN', 'DEBUG', 'EDITNOTES', 'FUN', 'HOST', 'LOGS', 'MAPPING', 'MASSBAN', 'MODERATOR', 'NAMECOLOR', 'PERMISSIONS', 'PII', 'QUERY', 'ROUND', 'SERVER', 'SPAWN', 'STEALTH', 'VAREDIT', 'VIEWNOTES') GROUP BY flag
UNION ALL
SELECT 'admin', flag, count(*) FROM admin_flag WHERE flag NOT IN ('ADMIN', 'ADMINWHO', 'ADMINCHAT', 'ADMINHELP', 'BAN', 'DEBUG', 'EDITNOTES', 'FUN', 'HOST', 'LOGS', 'MAPPING', 'MASSBAN', 'MODERATOR', 'NAMECOLOR', 'PERMISSIONS', 'PII', 'QUERY', 'ROUND', 'SERVER', 'SPAWN', 'STEALTH', 'VAREDIT', 'VIEWNOTES') GROUP BY flag;
