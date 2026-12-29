\c toll
\set ON_ERROR_STOP off
CREATE EXTENSION pg_bigm;
\pset pager off
\echo '=== pg_bigm 元数据 ==='
SELECT extname, extversion FROM pg_extension WHERE extname='pg_bigm';
SELECT show_bigm('赣A'), show_bigm('赣A1'), show_bigm('赣A12345'), show_bigm('昌九高速');

DROP TABLE IF EXISTS t_bigm;
CREATE TABLE t_bigm (LIKE t_plain);
INSERT INTO t_bigm SELECT * FROM t_plain;
CREATE INDEX ix_bigm_plate ON t_bigm USING gin (plate gin_bigm_ops);
CREATE INDEX ix_bigm_section ON t_bigm USING gin (section_name gin_bigm_ops);
CREATE INDEX ix_bigm_center ON t_bigm USING gin (center_name gin_bigm_ops);
ANALYZE t_bigm;
SELECT pg_size_pretty(pg_relation_size('ix_bigm_plate')) AS bigm_plate_idx,
       pg_size_pretty(pg_relation_size('ix_bigm_section')) AS bigm_section_idx,
       pg_size_pretty(pg_relation_size('ix_bigm_center')) AS bigm_center_idx;

\echo '=== pg_bigm 1/2/3 字符 LIKE（含 ILIKE 限制） ==='
SET enable_seqscan = off;
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_bigm WHERE plate LIKE '%赣%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_bigm WHERE plate LIKE '%赣A%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_bigm WHERE plate LIKE '%赣A1%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_bigm WHERE section_name LIKE '%昌九%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_bigm WHERE center_name LIKE '%吉安东%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_bigm WHERE plate ILIKE '%赣a%';
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_bigm WHERE plate ~ '赣A';
RESET enable_seqscan;
