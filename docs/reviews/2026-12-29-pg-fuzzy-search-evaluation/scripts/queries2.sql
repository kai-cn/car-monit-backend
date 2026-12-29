\c toll
\pset pager off
\echo '=== D2. 前缀/全车牌/后4位（真实时间范围 2026-10-02..10-03，数据存在） ==='
SET enable_seqscan = off;
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_btree WHERE plate LIKE '赣A%' AND pay_time >= '2026-10-02' AND pay_time < '2026-10-03';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_btree WHERE plate = (SELECT plate FROM t_btree LIMIT 1) AND pay_time >= '2026-10-01' AND pay_time < '2026-10-06';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '赣A%' AND pay_time >= '2026-10-02' AND pay_time < '2026-10-03';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_btree WHERE right(plate,4) = '1234' AND pay_time >= '2026-10-01' AND pay_time < '2026-10-06';
RESET enable_seqscan;

\echo '=== E2. 两个中等选择率模糊条件：独立 GIN 的 BitmapAnd vs 单组合 GIN ==='
SET enable_seqscan = off;
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT count(*) FROM t_trgm_sep
WHERE pay_time >= '2026-10-01' AND pay_time < '2026-10-06'
  AND section_name LIKE '%昌九%' AND center_name LIKE '%吉安东%';

EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT count(*) FROM t_combo
WHERE pay_time >= '2026-10-01' AND pay_time < '2026-10-06'
  AND section_id = 1 AND center_id = 1
  AND section_name LIKE '%昌九%' AND center_name LIKE '%吉安东%';

EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT id, pay_time, plate, section_name, center_name FROM t_combo
WHERE pay_time >= '2026-10-01' AND pay_time < '2026-10-06'
  AND section_id = 1 AND center_id = 1
  AND plate LIKE '%123%' AND section_name LIKE '%昌九%' AND center_name LIKE '%吉安东%'
ORDER BY pay_time DESC LIMIT 50;
RESET enable_seqscan;

\echo '=== G. 结果正确性：1/2/3 字模式，强制 GIN 与顺序扫描计数一致 ==='
SET enable_seqscan = on;
SELECT 'seq-1char' AS mode, count(*) FROM t_trgm_sep WHERE plate LIKE '%赣%'
UNION ALL SELECT 'seq-2char', count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A%'
UNION ALL SELECT 'seq-3char', count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A1%';
SET enable_seqscan = off;
SELECT 'gin-1char' AS mode, count(*) FROM t_trgm_sep WHERE plate LIKE '%赣%'
UNION ALL SELECT 'gin-2char', count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A%'
UNION ALL SELECT 'gin-3char', count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A1%';
RESET enable_seqscan;
