#!/usr/bin/env bash
# @description 对比 MySQL 与 PG 中可疑列的原始类型
set -uo pipefail
docker exec mysql8.0 mysql -uroot -proot -N -B -e "
select concat(table_name,'|',column_name,'|',column_type) from information_schema.columns
where table_schema='carmonitdb' and (
 (table_name='gen_table' and column_name='table_id')
 or (table_name='gen_table_column' and column_name='table_id')
 or (column_name in ('platecolorcode','platetypecode'))
 or (table_name='ods_szdn_section' and column_name in ('start_pile_no','end_pile_no'))
);" 2>/dev/null
echo '--- PG ---'
set -a; . /srv/compose/wsl-services/.env; set +a
PGPASSWORD="$PG18_PASSWORD" psql -h 127.0.0.1 -p 5433 -U postgres -d traffic -X -t -A -F'|' -c "
select table_name,column_name,data_type from information_schema.columns
where table_schema='carmonit' and (
 table_name in ('gen_table','gen_table_column') and column_name='table_id'
 or column_name in ('platecolorcode','platetypecode')
 or (table_name='ods_szdn_section' and column_name in ('start_pile_no','end_pile_no'))
) order by 1,2;"
