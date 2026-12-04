import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const database = process.env.SYMPOSIUM_ARCHIVE_TEST_DATABASE;
assert(database && /^symposium_[a-z_]+_test$/.test(database), 'Use an isolated Symposium test database.');
const args = ['-X', '-h', '127.0.0.1', '-p', process.env.SYMPOSIUM_TEST_PGPORT || '55438', '-U', 'symposium_test', '-d', database, '-v', 'ON_ERROR_STOP=1'];
function sql(statement) {
    const result = spawnSync('psql', [...args, '-At', '-c', statement], {encoding: 'utf8'});
    assert.equal(result.status, 0, result.stderr);
    return result.stdout.trim();
}
assert.equal(sql('SELECT count(*) FROM public.articles'), '0', 'The fixture requires an empty database.');
sql(`
    CREATE SCHEMA legacy_import;
    CREATE TABLE legacy_import.source_rows (table_name text, data jsonb);
    INSERT INTO public.articles (id,en_title,title_year,pap_status,pre_type,paper_approved)
    SELECT id, 'Archive ' || id,
        CASE WHEN id <= 156 THEN '2018' ELSE '2019' END,
        '0', CASE WHEN id <= 98 OR id BETWEEN 157 AND 306 THEN '97' ELSE '98' END,
        false FROM generate_series(1,343) id;
    INSERT INTO public.articles (id,en_title,title_year,pap_status,pre_type,paper_approved)
    VALUES (344,'Deleted','2018','3','97',false),
           (345,'New draft','2018','0','97',false),
           (346,'Changed archive','2019','0','97',false),
           (347,'Other year','2026','0','97',false);
    INSERT INTO legacy_import.source_rows
    SELECT 'articles', to_jsonb(a) FROM public.articles a WHERE id <> 345;
    UPDATE public.articles SET en_title='Edited after import' WHERE id=346;
`);
const script = fileURLToPath(new URL('../scripts/publish-legacy-archives.sql', import.meta.url));
for (let attempt = 0; attempt < 2; attempt++) {
    const result = spawnSync('psql', [...args, '-f', script], {encoding: 'utf8'});
    assert.equal(result.status, 0, result.stderr);
    assert.equal(sql('SELECT count(*) FROM public.articles WHERE legacy_archive_published'), '343');
    assert.equal(sql('SELECT count(*) FROM public.articles WHERE paper_approved'), '0');
    assert.equal(sql('SELECT count(*) FROM public.articles WHERE id >= 344 AND legacy_archive_published'), '0');
}
sql("UPDATE public.articles SET en_title='No longer matches' WHERE id=1; UPDATE public.articles SET legacy_archive_published=false WHERE id=2;");
const rejected = spawnSync('psql', [...args, '-f', script], {encoding: 'utf8'});
assert.notEqual(rejected.status, 0);
assert.match(rejected.stderr, /Legacy archive counts changed/);
assert.equal(sql('SELECT legacy_archive_published FROM public.articles WHERE id=2'), 'f');
console.log('Archive backfill passed: 343 exact legacy records, idempotency, approval preservation, deleted/new/changed/year exclusions and count-mismatch rollback.');
