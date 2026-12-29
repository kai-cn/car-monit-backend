\set ON_ERROR_STOP on
DROP DATABASE IF EXISTS toll;
CREATE DATABASE toll;
\c toll
CREATE EXTENSION pg_trgm;
CREATE EXTENSION btree_gin;

DROP TABLE IF EXISTS t_plain;
CREATE TABLE t_plain (
  id bigint,
  pay_time timestamp,
  plate text,
  section_name text,
  center_name text,
  section_id int,
  center_id int
);

INSERT INTO t_plain
SELECT
  g,
  timestamp '2026-10-01 00:00:00' + ((g % 7776000) * interval '1 second'),
  (ARRAY['赣','湘','粤','浙','苏','皖','鄂','闽'])[1 + (g % 8)]
    || (ARRAY['A','B','C','D','E','F','G','H'])[1 + ((g / 8) % 8)]
    || lpad((((g::bigint * 7919) % 100000)::text), 5, '0'),
  (ARRAY['昌九高速九江段','昌九高速南昌段','赣粤高速赣州段','大广高速吉安段','沪昆高速宜春段','福银高速抚州段','济广高速上饶段','杭瑞高速景德镇段'])[1 + ((g / 13) % 8)],
  (ARRAY['吉安东管理中心','南昌管理中心','赣州管理中心','九江管理中心','抚州管理中心','宜春管理中心','上饶管理中心','萍乡管理中心'])[1 + ((g / 17) % 8)],
  1 + ((g / 13) % 8),
  1 + ((g / 17) % 8)
FROM generate_series(1, 500000) g;
ANALYZE t_plain;

-- 1) 仅 B-tree（车牌前缀/全车牌 + 时间）
DROP TABLE IF EXISTS t_btree;
CREATE TABLE t_btree (LIKE t_plain);
INSERT INTO t_btree SELECT * FROM t_plain;
CREATE INDEX ix_btree_plate_time ON t_btree (plate text_pattern_ops, pay_time);
CREATE INDEX ix_btree_tail ON t_btree (right(plate,4), pay_time);
CREATE INDEX ix_btree_time ON t_btree (pay_time);
ANALYZE t_btree;

-- 2) 三个独立 trgm GIN（被禁止的反例）
DROP TABLE IF EXISTS t_trgm_sep;
CREATE TABLE t_trgm_sep (LIKE t_plain);
INSERT INTO t_trgm_sep SELECT * FROM t_plain;
CREATE INDEX ix_sep_plate ON t_trgm_sep USING gin (plate gin_trgm_ops);
CREATE INDEX ix_sep_section ON t_trgm_sep USING gin (section_name gin_trgm_ops);
CREATE INDEX ix_sep_center ON t_trgm_sep USING gin (center_name gin_trgm_ops);
ANALYZE t_trgm_sep;

-- 3) 单组合 GIN（等值列前导 + 三个 trgm 列）
DROP TABLE IF EXISTS t_combo;
CREATE TABLE t_combo (LIKE t_plain);
INSERT INTO t_combo SELECT * FROM t_plain;
CREATE INDEX ix_combo_gin ON t_combo USING gin (section_id, center_id, plate gin_trgm_ops, section_name gin_trgm_ops, center_name gin_trgm_ops) WITH (gin_pending_list_limit = 65536);
ANALYZE t_combo;

SELECT relname, pg_size_pretty(pg_relation_size(oid)) AS heap
FROM pg_class WHERE relname IN ('t_plain','t_btree','t_trgm_sep','t_combo') ORDER BY relname;

SELECT c.relname AS table_name, i.relname AS index_name,
       pg_size_pretty(pg_relation_size(i.oid)) AS idx_size,
       i.reloptions
FROM pg_index x
JOIN pg_class c ON c.oid = x.indrelid
JOIN pg_class i ON i.oid = x.indexrelid
WHERE c.relname IN ('t_btree','t_trgm_sep','t_combo')
ORDER BY c.relname, i.relname;
