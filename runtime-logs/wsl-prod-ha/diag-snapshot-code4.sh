#!/usr/bin/env bash
set -uo pipefail
A=/mnt/d/work/IdeaProjects/car-monit-api
f="$A/pro-business-api/src/main/resources/mapper/OdsRtSzdnSnapshotFlowAddcodeMapper.xml"
[ -f "$f" ] || f=$(find "$A/pro-business-api/src/main" -iname 'OdsRtSzdnSnapshotFlowAddcodeMapper.xml' | head -1)
echo "=== xml lines 45-145 ==="
sed -n '45,145p' "$f"
echo "=== index defs ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select indexname, indexdef from pg_indexes where schemaname='jl_data01' and tablename='ods_rt_szdn_snapshot_flow_addcode'"
echo "=== data time range/type ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select min(snapshottime), max(snapshottime) from (select snapshottime from jl_data01.ods_rt_szdn_snapshot_flow_addcode order by big_id desc limit 1) x; select column_name from information_schema.columns where table_schema='jl_data01' and table_name='ods_rt_szdn_snapshot_flow_addcode' and column_name ilike '%type%' order by 1;"
echo "=== backend timeout config ==="
grep -n -E 'vehicleMonitor|baseUrl|timeout' "$A/../car-monit-backend/ruoyi-admin/src/main/resources/application.yml" | head -20
