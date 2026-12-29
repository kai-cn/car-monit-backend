#!/usr/bin/env bash
set -uo pipefail
ROOT_A=/mnt/d/work/IdeaProjects/car-monit-api
ROOT_B=/mnt/d/work/IdeaProjects/car-monit-backend-new
echo "=== api Started ==="
grep -a -E 'Started EcBusinessApiApplication|Tomcat started|inited|dataSource-1' "$ROOT_A/runtime-logs/api-prod.log" | head -10
echo "=== api log size ==="
ls -lh "$ROOT_A/runtime-logs/api-prod.log" "$ROOT_B/runtime-logs/backend-prod.log"
echo "=== pg18 connections ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select application_name, client_addr, state, count(*) from pg_stat_activity where datname='traffic' group by 1,2,3 order by 4 desc"
echo "=== mysql connections ==="
docker exec mysql8.0 mysql -uroot -proot -N -e "select user,host,db,command from information_schema.processlist where db='carmonitdb'" 2>/dev/null | head -10
echo "=== backend Started ==="
grep -a -E 'Started RuoYiApplication|Tomcat started|启动成功|RuoYiApplication' "$ROOT_B/runtime-logs/backend-prod.log" | tail -5
echo "=== backend recent errors (last 5 distinct) ==="
grep -a -E 'ERROR|Exception' "$ROOT_B/runtime-logs/backend-prod.log" | tail -8 | cut -c1-220
echo "=== api recent errors ==="
grep -a -E 'ERROR|Exception' "$ROOT_A/runtime-logs/api-prod.log" | tail -8 | cut -c1-220
echo "=== captcha probe ==="
curl -sS -m 10 -o /tmp/cap.json -w '%{http_code}\n' http://127.0.0.1:9989/captchaImage
head -c 300 /tmp/cap.json; echo
echo "=== top procs ==="
ps -eo pid,pcpu,rss,comm --sort=-pcpu | head -8
