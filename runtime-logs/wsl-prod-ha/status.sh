#!/usr/bin/env bash
set -uo pipefail
echo "=== units ==="
systemctl is-active car-monit-api car-monit-backend front-new-ha-vip-proxy
echo "=== containers ==="
docker ps --format '{{.Names}}\t{{.Status}}\t{{.Ports}}' | head -20
echo "=== log sizes ==="
ls -lh /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log
echo "=== api errors count (last 2000 lines) ==="
tail -n 2000 /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log | grep -a -c 'ERROR' || true
echo "=== backend errors count (last 2000 lines) ==="
tail -n 2000 /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log | grep -a -c 'ERROR' || true
echo "=== api recent distinct ERROR lines ==="
grep -a 'ERROR' /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-prod.log | sed 's/\x1b\[[0-9;]*m//g' | cut -c1-180 | sort | uniq -c | sort -rn | head -8
echo "=== pg18 activity ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select application_name, state, count(*) from pg_stat_activity where datname='traffic' group by 1,2 order by 3 desc" 2>&1
echo "=== kafka lag ==="
docker exec kafka4.4 /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server 127.0.0.1:9092 --describe --group snapshot-flow-consumer-group 2>&1 | head -8
echo "=== memory ==="
free -h
ps -eo pid,pcpu,rss,comm --sort=-pcpu | head -8
echo "=== api mappings ==="
grep -rn -E '@(Get|Post|Request)Mapping' /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/src/main/java/com/ruoyi/base/controller | grep -E 'health|test|v3|api/v1' | head -20
