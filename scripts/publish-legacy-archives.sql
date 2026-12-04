\set ON_ERROR_STOP on
BEGIN;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '30s';
LOCK TABLE public.articles IN SHARE ROW EXCLUSIVE MODE;

-- Only unchanged records that the retained Laravel snapshot already exposed.
CREATE TEMP TABLE legacy_archive_candidates ON COMMIT DROP AS
SELECT a.id, a.title_year, a.pre_type
FROM legacy_import.source_rows s
JOIN public.articles a ON a.id::text = s.data->>'id'
WHERE s.table_name = 'articles'
  AND s.data->>'title_year' IN ('2018', '2019')
  AND s.data->>'pap_status' <> '3'
  AND s.data->>'pre_type' IN ('97', '116', '463', '98')
  AND a.title_year = s.data->>'title_year'
  AND a.pre_type = s.data->>'pre_type'
  AND a.en_title IS NOT DISTINCT FROM s.data->>'en_title'
  AND a.pap_status <> '3';
ALTER TABLE legacy_archive_candidates ADD PRIMARY KEY (id);

DO $$
BEGIN
  IF (SELECT count(*) FROM legacy_archive_candidates) <> 343
     OR (SELECT count(*) FROM legacy_archive_candidates WHERE title_year = '2018' AND pre_type IN ('97','116','463')) <> 98
     OR (SELECT count(*) FROM legacy_archive_candidates WHERE title_year = '2018' AND pre_type = '98') <> 58
     OR (SELECT count(*) FROM legacy_archive_candidates WHERE title_year = '2019' AND pre_type IN ('97','116','463')) <> 150
     OR (SELECT count(*) FROM legacy_archive_candidates WHERE title_year = '2019' AND pre_type = '98') <> 37 THEN
    RAISE EXCEPTION 'Legacy archive counts changed; review the source snapshot before publishing.';
  END IF;
END $$;

UPDATE public.articles a
SET legacy_archive_published = true
FROM legacy_archive_candidates c
WHERE a.id = c.id AND NOT a.legacy_archive_published;

SELECT a.title_year, a.pre_type, count(*) AS archive_publications
FROM public.articles a
JOIN legacy_archive_candidates c ON c.id = a.id
WHERE a.legacy_archive_published
GROUP BY a.title_year, a.pre_type
ORDER BY a.title_year, a.pre_type;
COMMIT;
