#!/usr/bin/env bash
# @description 迁移前置盘点：MySQL carmonitdb 规模、PG traffic 现状
set -uo pipefail
MYSQL_PW=$(docker inspect mysql8.0 --format '{{range .Config.Env}}{{println .}}{{end}}' | sed -n 's/^MYSQL_ROOT_PASSWORD=//p')
echo "===== MySQL 库表统计 ====="
docker exec -e MYSQL_PWD="$MYSQL_PW" mysql8.0 mysql -uroot -N -e "
select table_schema, count(*) tables, round(sum(data_length+index_length)/1024/1024,1) mb
from information_schema.tables
where table_schema not in ('mysql','sys','information_schema','performance_schema')
group by table_schema;"
echo
echo "===== carmonitdb 表清单（表名/行数估计/MB）====="
docker exec -e MYSQL_PWD="$MYSQL_PW" mysql8.0 mysql -uroot -N -e "
select table_name, table_rows, round((data_length+index_length)/1024/1024,2)
from information_schema.tables where table_schema='carmonitdb' order by table_name;" | tee /tmp/carmonitdb-tables.tsv | wc -l
echo "--- 前 40 张 ---"
head -40 /tmp/carmonitdb-tables.tsv
echo
echo "===== carmonitdb 字符集/排序规则 ====="
docker exec -e MYSQL_PWD="$MYSQL_PW" mysql8.0 mysql -uroot -N -e "
select table_name, table_collation from information_schema.tables where table_schema='carmonitdb' limit 5;"
echo
echo "===== PG 18 现状 ====="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select nspname from pg_namespace where nspname not like 'pg_%' and nspname<>'information_schema';"
echo "--- 各 schema 表数 ---"
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select schemaname||'='||count(*) from pg_tables where schemaname not in ('pg_catalog','information_schema') group by 1 order by 1;"
echo "--- 已有数据库 ---"
docker exec cmt-pg18 psql -U postgres -Atc "select datname from pg_database where datistemplate=false;"
echo "--- 已安装扩展 ---"
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select extname from pg_extension;"
