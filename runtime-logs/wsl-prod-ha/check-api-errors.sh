#!/usr/bin/env bash
set -uo pipefail
echo "=== plate color error context ==="
grep -a -n -A6 'plate_color 字典加载失败' /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log | tail -20 | sed 's/\x1b\[[0-9;]*m//g'
echo "=== backend traffic-api logs ==="
grep -a -n -E 'traffic-api|TrafficApi|contract|capabilities|9902' /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log | tail -20 | cut -c1-220
echo "=== api capabilities probe ==="
curl -sS -m 8 -w '\nHTTP=%{http_code}\n' http://127.0.0.1:9902/api/v3/export/capabilities | head -30
echo "=== api minimal query probe (no token loopback) ==="
curl -sS -m 8 -w '\nHTTP=%{http_code}\n' http://127.0.0.1:9902/api/v1/unified/dicts 2>&1 | head -10
