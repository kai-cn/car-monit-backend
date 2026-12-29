#!/usr/bin/env bash
set -uo pipefail
LOG=/mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log
echo "=== incremental/full sync log lines ==="
grep -a -E '开始全量同步|全量同步|增量同步|开始增量同步' "$LOG" | tail -10 | cut -c1-180 || true
echo "=== plate_color errors after restart (last 5 lines) ==="
grep -a 'plate_color 字典加载失败' "$LOG" | tail -3 | cut -c1-160 || true
echo "=== kafka_message_record errors after restart ==="
grep -a 'kafka_message_record' "$LOG" | grep -E 'does not exist|ERROR' | tail -3 | cut -c1-180 || true
echo "=== api log size ==="
ls -lh "$LOG"
echo "=== api unit state ==="
systemctl is-active car-monit-api car-monit-backend
echo "=== ports ==="
for p in 9989 9902 5443 5433 8088; do (echo >/dev/tcp/127.0.0.1/$p) >/dev/null 2>&1 && echo "$p=OPEN" || echo "$p=closed"; done
echo "=== api log last 5 lines ==="
tail -n 5 "$LOG" | sed 's/\x1b\[[0-9;]*m//g' | cut -c1-200
