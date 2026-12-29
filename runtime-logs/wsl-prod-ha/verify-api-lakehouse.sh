#!/usr/bin/env bash
set -uo pipefail
echo "=== git branches ==="
printf 'backend: %s @ %s\n' "$(cd /mnt/d/work/IdeaProjects/car-monit-backend-new && git branch --show-current)" "$(cd /mnt/d/work/IdeaProjects/car-monit-backend-new && git rev-parse --short HEAD)"
printf 'api: %s @ %s\n' "$(cd /mnt/d/work/IdeaProjects/car-monit-api && git branch --show-current)" "$(cd /mnt/d/work/IdeaProjects/car-monit-api && git rev-parse --short HEAD)"
echo "=== api process/jdk ==="
ps -eo pid,args | grep pro-business-api | grep -v grep | head -1 | cut -c1-200
echo "=== api jar ==="
ls -lh /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/target/pro-business-api-1.0.jar
echo "=== services ==="
systemctl is-active car-monit-api car-monit-backend front-new-ha-vip-proxy
echo "=== ports ==="
for p in 9989 9902 8088; do (echo >/dev/tcp/127.0.0.1/$p) >/dev/null 2>&1 && echo "$p=OPEN" || echo "$p=closed"; done
echo "=== api capabilities ==="
TOKEN="$(sed -n 's/^TRAFFIC_INTERNAL_TOKEN=//p' /srv/env/wsl-prod.env)"
curl -sS -m 8 -H "X-Internal-Token: $TOKEN" -o /tmp/cap.json -w 'HTTP=%{http_code}\n' http://127.0.0.1:9902/api/v3/export/capabilities
head -c 120 /tmp/cap.json; echo
echo "=== pg18 connections ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select application_name, state, count(*) from pg_stat_activity where datname='traffic' group by 1,2 order by 3 desc"
echo "=== new branch tables ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select 'dim_plate_color', count(*) from jl_data01.dim_plate_color union all select 'ctl.leader_epoch', count(*) from ctl.leader_epoch"
echo "=== api recent errors (log size) ==="
wc -c /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log
grep -a -c 'ERROR' /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log || true
