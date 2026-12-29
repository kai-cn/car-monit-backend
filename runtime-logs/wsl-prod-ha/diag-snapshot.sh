#!/usr/bin/env bash
set -uo pipefail
TOKEN="$(sed -n 's/^TRAFFIC_INTERNAL_TOKEN=//p' /srv/env/wsl-prod.env)"
URL='http://127.0.0.1:9902/base/snapshotflow/list?pageNum=1&pageSize=10&applyTime1=2026-12-23%2000%3A00%3A00&applyTime2=2026-12-23%2013%3A50%3A56&type=2'
echo "=== direct api snapshotflow timing (45s max) ==="
curl -sS -m 45 -H "X-Internal-Token: $TOKEN" -w '\nHTTP=%{http_code} time=%{time_total}s\n' "$URL" -o /tmp/snap.out
wc -c /tmp/snap.out
head -c 800 /tmp/snap.out; echo
echo "=== backend log around user error ==="
grep -a -n -E '数据服务暂不可用|UNAUTHORIZED|/base/snapshotflow/list|/base/feerecords/list' /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log | tail -30 | cut -c1-260
