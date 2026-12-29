#!/usr/bin/env bash
set -uo pipefail
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== mapper select list ==="
grep -rn -A60 'selectOdsRtSzdnSnapshotFlowAddcodeList' "$A/pro-business-api/src/main/resources" | head -90
echo "=== controller service ==="
grep -rn -E 'snapshotflow|applyTime1|applyTime2' "$A/pro-business-api/src/main/java/com/ruoyi/base/service" | head -30
echo "=== pg table/index ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode; select indexname from pg_indexes where schemaname='jl_data01' and tablename='ods_rt_szdn_snapshot_flow_addcode'; select column_name,data_type from information_schema.columns where table_schema='jl_data01' and table_name='ods_rt_szdn_snapshot_flow_addcode' and column_name in ('snapshottime','applytime','apply_time','type','big_id') order by 1;"
