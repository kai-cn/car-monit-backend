#!/usr/bin/env bash
set -uo pipefail
echo "=== units ==="
systemctl is-active car-monit-api car-monit-backend 2>&1 || true
systemctl is-enabled car-monit-api car-monit-backend 2>&1 || true
echo "=== ports ==="
for p in 9989 9902; do
  if (echo >/dev/tcp/127.0.0.1/$p) >/dev/null 2>&1; then echo "$p=OPEN"; else echo "$p=closed"; fi
done
echo "=== java procs ==="
ps -eo pid,args | grep -E 'ruoyi-admin\.jar|pro-business-api' | grep -v grep || echo none
echo "=== other running ==="
systemctl is-active front-new-ha-vip-proxy 2>&1 || true
