#!/usr/bin/env bash
set -uo pipefail
echo "=== table size/relkind ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select c.relname, c.relkind, a.amname, pg_size_pretty(pg_total_relation_size(c.oid)), c.reltuples::bigint from pg_class c join pg_namespace n on n.oid=c.relnamespace left join pg_am a on a.oid=c.relam where n.nspname='jl_data01' and c.relname='ods_rt_szdn_snapshot_flow_addcode';"
echo "=== citus tables ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select table_name, citus_table_type, shard_count, distribution_column from citus_tables where table_name like '%snapshot%';" 2>&1 | head -10
echo "=== disk ==="
df -h / | tail -1
echo "=== orgcode distribution sample ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select orgcode, count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode where snapshottime between '2026-09-18 00:00:00' and '2026-09-19 00:00:00' group by 1 order by 2 desc limit 5;" 2>&1 | head -10
echo "=== recent backend logs for feerecords after auth disable ==="
grep -a -n -E '15:3[0-9]:|16:0[0-9]:' /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log | grep -E 'feerecords|snapshotflow|UNAUTHORIZED|TIMEOUT|查询失败' | tail -10 | cut -c1-220
