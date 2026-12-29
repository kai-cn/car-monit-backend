#!/usr/bin/env bash
set -uo pipefail
echo "=== stop & disable units (avoid auto-start conflicting with IDEA) ==="
sudo systemctl disable --now car-monit-api.service car-monit-backend.service 2>&1 | tail -6
sleep 3
echo "=== unit states ==="
systemctl is-active car-monit-api car-monit-backend || true
echo "=== port checks (9989/9902 should be closed) ==="
for p in 9989 9902; do
  if (echo >/dev/tcp/127.0.0.1/$p) >/dev/null 2>&1; then echo "$p=OPEN"; else echo "$p=closed"; fi
done
echo "=== java processes related to backend/api ==="
ps -eo pid,args | grep -E 'ruoyi-admin\.jar|pro-business-api' | grep -v grep || echo "none"
echo "=== other services left running ==="
systemctl is-active front-new-ha-vip-proxy || true
docker ps --format '{{.Names}}\t{{.Status}}' | grep -E 'front-new-nginx-ha|cmt-pg18|mysql8.0|redis-single|kafka4.4|es9' || true
