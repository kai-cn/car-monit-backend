#!/usr/bin/env bash
set -uo pipefail
echo "=== redis keyspace ==="
docker exec redis-single redis-cli dbsize
docker exec redis-single redis-cli --scan --pattern '*' | sed -E 's/[0-9a-f-]{8,}/*/g; s/:[0-9]+$/:N/' | sort | uniq -c | sort -rn | head -30
echo "=== pg counts ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select 'snapshot', count(*) from jl_data01.ods_rt_szdn_snapshot_flow_addcode union all select 'outbox', count(*) from jl_data01.search_sync_outbox union all select 'outbox_v2', count(*) from jl_data01.search_sync_outbox_v2 union all select 'trail', count(*) from jl_data01.zdata_trail_fitting" 2>&1
echo "=== sendReliableMessage callers ==="
cd /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/src/main/java
grep -rn 'sendReliableMessage' . | head -20
echo "=== api log latest lines ==="
tail -n 3 /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log | cut -c1-200
ls -lh /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log
free -h
