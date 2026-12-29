\c toll
\pset pager off
\echo '=== H. 分区父表 CONCURRENTLY 限制 ==='
DROP TABLE IF EXISTS t_part CASCADE;
CREATE TABLE t_part (id bigint, pay_time timestamp, plate text, section_id int) PARTITION BY RANGE (pay_time);
CREATE TABLE t_part_202610 PARTITION OF t_part FOR VALUES FROM ('2026-10-01') TO ('2026-11-01');
CREATE TABLE t_part_202611 PARTITION OF t_part FOR VALUES FROM ('2026-11-01') TO ('2026-12-01');
\set ON_ERROR_STOP off
CREATE INDEX CONCURRENTLY ix_part_time ON t_part (pay_time);
\set ON_ERROR_STOP on

\echo '=== I. 逐分区 CONCURRENTLY 建索引 + 父表 ATTACH ==='
CREATE INDEX CONCURRENTLY ix_p202610_fuzzy ON t_part_202610 USING gin (section_id, plate gin_trgm_ops) WITH (gin_pending_list_limit = 65536);
CREATE INDEX CONCURRENTLY ix_p202611_fuzzy ON t_part_202611 USING gin (section_id, plate gin_trgm_ops) WITH (gin_pending_list_limit = 65536);
-- 父表同定义 CREATE INDEX（观察是否复用/attach 子索引）
CREATE INDEX ix_part_fuzzy ON t_part USING gin (section_id, plate gin_trgm_ops) WITH (gin_pending_list_limit = 65536);
SELECT c.relname AS parent_idx, ch.relname AS child_idx, i.indisvalid
FROM pg_index i
JOIN pg_class c ON c.oid = i.indexrelid
JOIN pg_inherits inh ON inh.inhparent = i.indexrelid
JOIN pg_class ch ON ch.oid = inh.inhrelid
WHERE c.relname = 'ix_part_fuzzy' ORDER BY ch.relname;

\echo '=== J. 显式 ALTER INDEX ATTACH PARTITION ==='
DROP INDEX IF EXISTS ix_part_fuzzy;
DROP INDEX IF EXISTS ix_p202610_fuzzy;
DROP INDEX IF EXISTS ix_p202611_fuzzy;
CREATE INDEX ix_p202610_fuzzy ON t_part_202610 USING gin (section_id, plate gin_trgm_ops) WITH (gin_pending_list_limit = 65536);
CREATE INDEX ix_p202611_fuzzy ON t_part_202611 USING gin (section_id, plate gin_trgm_ops) WITH (gin_pending_list_limit = 65536);
CREATE INDEX ix_part_fuzzy ON ONLY t_part USING gin (section_id, plate gin_trgm_ops) WITH (gin_pending_list_limit = 65536);
ALTER INDEX ix_part_fuzzy ATTACH PARTITION ix_p202610_fuzzy;
ALTER INDEX ix_part_fuzzy ATTACH PARTITION ix_p202611_fuzzy;
SELECT c.relname AS parent_idx, ch.relname AS child_idx, i.indisvalid
FROM pg_index i
JOIN pg_class c ON c.oid = i.indexrelid
JOIN pg_inherits inh ON inh.inhparent = i.indexrelid
JOIN pg_class ch ON ch.oid = inh.inhrelid
WHERE c.relname = 'ix_part_fuzzy' ORDER BY ch.relname;

\echo '=== K. per-index reloption 与修改 ==='
ALTER INDEX ix_p202610_fuzzy SET (gin_pending_list_limit = 131072);
SELECT relname, reloptions FROM pg_class WHERE relname IN ('ix_p202610_fuzzy','ix_p202611_fuzzy','ix_part_fuzzy') ORDER BY relname;

\echo '=== L. pg_bigm 组合 GIN + btree_gin ==='
\set ON_ERROR_STOP off
DROP INDEX IF EXISTS ix_bigm_combo;
CREATE INDEX ix_bigm_combo ON t_bigm USING gin (section_id, plate gin_bigm_ops) WITH (gin_pending_list_limit = 65536);
\set ON_ERROR_STOP on
SELECT relname, reloptions, pg_size_pretty(pg_relation_size(oid)) FROM pg_class WHERE relname='ix_bigm_combo';
