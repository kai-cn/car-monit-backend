#!/usr/bin/env bash
set -uo pipefail
echo "=== units ==="
systemctl is-active car-monit-api car-monit-backend
echo "=== ports ==="
for p in 9989 9902 5433 3307 6379 9092 9200; do
  if timeout 2 bash -c "</dev/tcp/127.0.0.1/$p" >/dev/null 2>&1; then echo "$p=OPEN"; else echo "$p=closed"; fi
done
echo "=== api log tail ==="
tail -n 60 /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log 2>&1 | sed 's/\x1b\[[0-9;]*m//g' | tail -n 40
echo "=== backend log tail ==="
tail -n 80 /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log 2>&1 | sed 's/\x1b\[[0-9;]*m//g' | tail -n 50
echo "=== http probes ==="
for u in http://127.0.0.1:9989/captchaImage http://127.0.0.1:9902/health http://127.0.0.1:9902/ ; do
  echo -n "$u -> "; curl -sS -m 8 -o /tmp/probe.out -w '%{http_code}\n' "$u" 2>&1; head -c 200 /tmp/probe.out; echo
done
