#!/usr/bin/env bash
# @description 深入盘点 carmonitdb 结构与迁移风险点
set -uo pipefail
MYSQL_PW=$(docker inspect mysql8.0 --format '{{range .Config.Env}}{{println .}}{{end}}' | sed -n 's/^MYSQL_ROOT_PASSWORD=//p')
M() { docker exec -e MYSQL_PWD="$MYSQL_PW" mysql8.0 mysql -uroot -N -e "$1"; }

echo "===== 全部 90 张表（按前缀归类）====="
M "select table_name from information_schema.tables where table_schema='carmonitdb' order by table_name;" | awk '{print}' | tee /tmp/all-tables.txt | sed -n '41,90p'
echo
echo "===== 视图/存储过程/触发器/事件 ====="
M "select 'VIEW',count(*) from information_schema.views where table_schema='carmonitdb'
   union all select 'ROUTINE',count(*) from information_schema.routines where routine_schema='carmonitdb'
   union all select 'TRIGGER',count(*) from information_schema.triggers where trigger_schema='carmonitdb'
   union all select 'EVENT',count(*) from information_schema.events where event_schema='carmonitdb';"
echo
echo "===== 外键 ====="
M "select count(*) from information_schema.referential_constraints where constraint_schema='carmonitdb';"
echo
echo "===== 列类型分布 ====="
M "select data_type, count(*) from information_schema.columns where table_schema='carmonitdb' group by 1 order by 2 desc;"
echo
echo "===== 自增列数量 ====="
M "select count(*) from information_schema.columns where table_schema='carmonitdb' and extra like '%auto_increment%';"
echo
echo "===== ON UPDATE CURRENT_TIMESTAMP 列数量 ====="
M "select count(*) from information_schema.columns where table_schema='carmonitdb' and extra like '%on update%';"
echo
echo "===== 无主键表 ====="
M "select t.table_name from information_schema.tables t where t.table_schema='carmonitdb' and t.table_type='BASE TABLE'
   and not exists (select 1 from information_schema.statistics s where s.table_schema=t.table_schema and s.table_name=t.table_name and s.index_name='PRIMARY');"
echo
echo "===== 索引数量 ====="
M "select count(distinct table_name, index_name) from information_schema.statistics where table_schema='carmonitdb';"
echo
echo "===== 最大表数据量 Top10（精确 count）====="
for t in $(M "select table_name from information_schema.tables where table_schema='carmonitdb' and table_type='BASE TABLE' order by table_rows desc limit 10;"); do
  printf '%-45s %s\n' "$t" "$(M "select count(*) from carmonitdb.\`$t\`;")"
done
