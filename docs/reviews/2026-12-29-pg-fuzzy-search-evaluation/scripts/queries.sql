\c toll
\pset pager off
\echo '=== A. show_trgm / 短模式语义 ==='
SELECT show_trgm('赣'), show_trgm('赣A'), show_trgm('赣A1'), show_trgm('赣A12345');

\echo '=== B. 2 字中文模式：GIN vs 顺序扫描结果对比（正确性） ==='
SET enable_seqscan = on;
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A%';
SET enable_seqscan = off;
SET enable_indexscan = on;
SET enable_bitmapscan = on;
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A%';

\echo '=== C. 1/2/3/4 字符 LIKE 在 trgm 表上的计划与耗时 ==='
SET enable_seqscan = on;
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A1%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%1234%';

SET enable_seqscan = off;
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A1%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%1234%';
RESET enable_seqscan;

\echo '=== D. 前缀 LIKE 与等值：B-tree vs trgm GIN ==='
SET enable_seqscan = off;
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_btree WHERE plate LIKE '赣A%' AND pay_time >= '2026-12-01' AND pay_time < '2026-12-08';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_btree WHERE plate = '赣A12345' AND pay_time >= '2026-12-01' AND pay_time < '2026-12-08';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '赣A%' AND pay_time >= '2026-12-01' AND pay_time < '2026-12-08';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_btree WHERE right(plate,4) = '2345' AND pay_time >= '2026-12-01' AND pay_time < '2026-12-08';
RESET enable_seqscan;

\echo '=== E. 多条件模糊：三个独立 GIN（BitmapAnd） vs 单组合 GIN ==='
SET enable_seqscan = off;
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT id, pay_time, plate, section_name, center_name FROM t_trgm_sep
WHERE pay_time >= '2026-12-01' AND pay_time < '2026-12-08'
  AND plate LIKE '%1234%' AND section_name LIKE '%昌九%' AND center_name LIKE '%吉安东%'
ORDER BY pay_time DESC LIMIT 50;

EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT id, pay_time, plate, section_name, center_name FROM t_combo
WHERE pay_time >= '2026-12-01' AND pay_time < '2026-12-08'
  AND section_id = 1 AND center_id = 1
  AND plate LIKE '%1234%' AND section_name LIKE '%昌九%' AND center_name LIKE '%吉安东%'
ORDER BY pay_time DESC LIMIT 50;
RESET enable_seqscan;

\echo '=== F. work_mem 与位图 lossy（不是“调大就解决”） ==='
SET enable_seqscan = off;
SET work_mem = '64kB';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A%';
SET work_mem = '32MB';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A%';
RESET work_mem;
RESET enable_seqscan;
