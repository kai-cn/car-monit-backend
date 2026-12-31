#!/usr/bin/env bash
# @description 检查宿主 PG 现有 opt3 表与数据量，并统计 opt3 seed 字典/基础表数据规模
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/31-inspect-pg-opt3.sh
# @dependencies 宿主 cmt-pg18 运行中
set -u
echo "== host PG traffic schemas/tables =="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select table_schema, count(*) from information_schema.tables where table_schema in ('jl_data01','carmonit','ctl') group by 1 order by 1"
echo "== host PG key table counts =="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select 'zdata_trail_fitting', count(*) from jl_data01.zdata_trail_fitting union all select 'ods_rt_szdn_snapshot_flow_addcode', count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode union all select 'ods_szdn_section', count(*) from jl_data01.ods_szdn_section union all select 'ods_szdn_gantry', count(*) from jl_data01.ods_szdn_gantry union all select 'ods_szdn_toll', count(*) from jl_data01.ods_szdn_toll union all select 'zdata_trail_cid_anchor', count(*) from jl_data01.zdata_trail_cid_anchor" 2>&1 | head -10
echo "== host PG opt3 new tables =="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select relname from pg_class c join pg_namespace n on n.oid=c.relnamespace where n.nspname='jl_data01' and relname in ('zdata_trail_cid_anchor','zdata_trail_fitting_patch','opt2_code_map','search_sync_outbox','dim_plate_color','ods_rt_szdn_snapshot_flow_addcode','ods_lwzxsfsj_fee_records_01') order by 1"
echo "== host PG tables count & total rows sample =="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select schemaname, count(*), pg_size_pretty(sum(pg_total_relation_size(schemaname||'.'||relname))) from pg_stat_user_tables where schemaname in ('jl_data01') group by 1" 2>&1 | head -5
echo
echo "== opt3 seed dictionary tables & insert counts =="
grep -oE 'INSERT INTO [a-zA-Z0-9_."]+' /mnt/d/work/IdeaProjects/car-monit-api/deploy/sql/opt3/02_seed_dictionary.sql | sed 's/INSERT INTO //; s/"//g' | sort | uniq -c | sort -rn | head -30
echo
echo "== flink runtime jars =="
ls -lh /srv/car-monit/runtime/flink/*.jar | head -12
echo
echo "== front-new static dist =="
ls /srv/ha-web/front-new 2>&1 | head -15
cat /srv/front-new-ha/docker/Dockerfile 2>/dev/null | head -40
