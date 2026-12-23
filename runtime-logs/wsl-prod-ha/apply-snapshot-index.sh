#!/usr/bin/env bash
# @description 为 cmt-pg18 jl_data01.ods_rt_szdn_snapshot_flow_addcode 增加
#              (orgcode, snapshottime DESC) 复合索引，加速 backend->api 门架抓拍列表
#              在 JiAnDong 数据范围下的分页/count 查询，避免超过 backend 2.5s 读超时。
# @author Tencent Hunyuan Hy
# @date 2026-12-23 16:05:00
# @usage bash apply-snapshot-index.sh
set -euo pipefail
echo "=== before ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select indexname from pg_indexes where schemaname='jl_data01' and tablename='ods_rt_szdn_snapshot_flow_addcode' order by 1;"
if docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select 1 from pg_indexes where schemaname='jl_data01' and indexname='idx_gantry_org_time'" | grep -q 1; then
  echo "index idx_gantry_org_time already exists"
else
  echo "=== creating index idx_gantry_org_time (100M rows columnar, may take minutes) ==="
  docker exec cmt-pg18 psql -U postgres -d traffic -v ON_ERROR_STOP=1 -c "SET maintenance_work_mem='256MB'; SET max_parallel_maintenance_workers=2; CREATE INDEX idx_gantry_org_time ON jl_data01.ods_rt_szdn_snapshot_flow_addcode USING btree (orgcode, snapshottime DESC); ANALYZE jl_data01.ods_rt_szdn_snapshot_flow_addcode(orgcode, snapshottime);"
fi
echo "=== after ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select indexname, indexdef from pg_indexes where schemaname='jl_data01' and tablename='ods_rt_szdn_snapshot_flow_addcode' order by 1;"
