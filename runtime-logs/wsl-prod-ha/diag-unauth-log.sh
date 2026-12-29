#!/usr/bin/env bash
set -uo pipefail
BLOG=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log
ALOG=/mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log
echo "=== backend recent snapshotflow/feerecords/UNAUTHORIZED ==="
grep -a -n -E 'snapshotflow|feerecords|UNAUTHORIZED|数据服务|X-Internal|ApiClient|internal' "$BLOG" | tail -60 | cut -c1-260
echo "=== backend log size/tail ==="
ls -lh "$BLOG"
tail -n 30 "$BLOG" | sed 's/\x1b\[[0-9;]*m//g' | cut -c1-220
echo "=== api log size/content ==="
ls -lh "$ALOG"
tail -n 80 "$ALOG" | sed 's/\x1b\[[0-9;]*m//g' | cut -c1-240
