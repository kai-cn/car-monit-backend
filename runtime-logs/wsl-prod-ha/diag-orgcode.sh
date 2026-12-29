#!/usr/bin/env bash
set -uo pipefail
echo "=== distinct orgcode (columnar scan may take ~8s) ==="
timeout 30 docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select orgcode, count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode group by 1 order by 2 desc limit 12;" 2>&1
echo "=== explain analyze representative count ==="
docker exec cmt-pg18 psql -U postgres -d traffic -c "EXPLAIN (ANALYZE, TIMING OFF, SUMMARY ON) SELECT count(0) FROM jl_data01.ods_rt_szdn_snapshot_flow_addcode t WHERE t.snapshottime >= to_timestamp('2026-12-23 00:00:00','yyyy-mm-dd HH24:MI:SS') AND t.snapshottime <= to_timestamp('2026-12-23 13:50:56','yyyy-mm-dd HH24:MI:SS') AND t.orgcode='030000011';" 2>&1 | head -30
echo "=== memory ==="
free -h | head -2
