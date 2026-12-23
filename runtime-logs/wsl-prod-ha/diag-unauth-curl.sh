#!/usr/bin/env bash
set -uo pipefail
TOKEN="$(sed -n 's/^TRAFFIC_INTERNAL_TOKEN=//p' /srv/env/wsl-prod.env)"
URL='http://127.0.0.1:9902/base/snapshotflow/list?pageNum=1&pageSize=10&applyTime1=2026-12-23%2000%3A00%3A00&applyTime2=2026-12-23%2013%3A50%3A56&type=2'
echo "=== api /base/snapshotflow/list with X-Internal-Token ==="
curl -sS -m 8 -H "X-Internal-Token: $TOKEN" -w '\nHTTP=%{http_code}\n' "$URL" | head -c 1000; echo
echo "=== api /base/snapshotflow/list without token ==="
curl -sS -m 8 -w '\nHTTP=%{http_code}\n' "$URL" | head -c 700; echo
echo "=== api /base/feerecords/list with token ==="
curl -sS -m 8 -H "X-Internal-Token: $TOKEN" -w '\nHTTP=%{http_code}\n' 'http://127.0.0.1:9902/base/feerecords/list?pageNum=1&pageSize=10&applyTime1=2026-12-23%2000%3A00%3A00&applyTime2=2026-12-23%2013%3A50%3A56&type=2' | head -c 900; echo
echo "=== backend controller call via local backend (no auth? use curl) ==="
echo "=== env keys presence ==="
grep -E '^TRAFFIC(_API)?_INTERNAL_TOKEN=' /srv/env/wsl-prod.env | sed 's/=.*/=<set>/'
