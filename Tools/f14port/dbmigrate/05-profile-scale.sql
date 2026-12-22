-- #Cythisiax Added - height and weight sliders for a database that was migrated before 02-migrate.sql carried them
-- over (the test server's migrated copy). Reads the fork's old profile heights from f14_archive. Run once the port
-- server has started on the database, so its migrations have made f14_profile_scale. Safe to run twice.
-- psql -v ON_ERROR_STOP=1 -f 05-profile-scale.sql
BEGIN;
INSERT INTO f14_profile_scale (profile_id, height, width)
SELECT o.profile_id, o.height, o.width
FROM f14_archive.profile o
JOIN profile p ON p.profile_id = o.profile_id
WHERE o.height > 0 AND o.width > 0 AND o.height <> 'NaN' AND o.width <> 'NaN'
ON CONFLICT (profile_id) DO NOTHING;
SELECT count(*) AS profile_scale_rows FROM f14_profile_scale;
COMMIT;
