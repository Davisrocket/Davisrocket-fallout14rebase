-- Run inside the database restored from the live dump, BEFORE 02-migrate.sql.
-- Moves the live tables aside into schema f14old and builds the empty port schema in public.
-- psql -v ON_ERROR_STOP=1 -v schema_file=/path/port-schema.fixed.sql -f 01-prepare.sql
\set ON_ERROR_STOP on
ALTER SCHEMA public RENAME TO f14old;
CREATE SCHEMA public;
\i :schema_file
