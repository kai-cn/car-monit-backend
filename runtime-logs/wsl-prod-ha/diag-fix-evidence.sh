#!/usr/bin/env bash
set -uo pipefail
echo "=== now ==="
date '+%F %T'
echo "=== backend recent list requests ==="
grep -a -n -E 'Path=/base/(snapshotflow|feerecords)/list|\[门架流水\]|\[收费流水\]|\[api\] 非 2xx' /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log | tail -15 | cut -c1-240
echo "=== direct api timings ==="
TOKEN="$(sed -n 's/^TRAFFIC_INTERNAL_TOKEN=//p' /srv/env/wsl-prod.env)"
for u in \
 'http://127.0.0.1:9902/base/snapshotflow/list?pageNum=1&pageSize=10&applyTime1=2026-12-23%2000%3A00%3A00&applyTime2=2026-12-23%2013%3A50%3A56&type=2' \
 'http://127.0.0.1:9902/base/feerecords/list?pageNum=1&pageSize=10&applyTime1=2026-12-23%2000%3A00%3A00&applyTime2=2026-12-23%2013%3A50%3A56&type=2'; do
  curl -sS -m 15 -H "X-Internal-Token: $TOKEN" -o /tmp/o.json -w '%{http_code} %{time_total}s ' "$u"; cat /tmp/o.json; echo
done
echo "=== index ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select indexdef from pg_indexes where schemaname='jl_data01' and indexname='idx_gantry_org_time'"
echo "=== services ==="
systemctl is-active car-monit-api car-monit-backend front-new-ha-vip-proxy
