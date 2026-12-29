#!/usr/bin/env bash
set -uo pipefail
cp /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/src/main/resources/application.yml /mnt/d/work/runtime-logs/wsl-prod-ha/api-application.yml
cp /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/src/main/resources/application.yml /mnt/d/work/runtime-logs/wsl-prod-ha/backend-application.yml
cp /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/src/main/resources/application-druid.yml /mnt/d/work/runtime-logs/wsl-prod-ha/backend-application-druid.yml
cp /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/src/main/resources/application-optimization.yml /mnt/d/work/runtime-logs/wsl-prod-ha/api-application-optimization.yml
ls -la /mnt/d/work/runtime-logs/wsl-prod-ha/
echo "=== pg18 traffic tables ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select count(*) from information_schema.tables where table_schema='public'" 2>&1
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select schemaname, count(*) from pg_tables group by 1 order by 2 desc limit 10" 2>&1
echo "=== pg18 users ==="
docker exec cmt-pg18 psql -U postgres -Atc "select rolname from pg_roles where rolcanlogin" 2>&1
echo "=== og7 dbs ==="
docker exec og7 bash -lc 'source /home/omm/.bashrc >/dev/null 2>&1; gsql -d postgres -p 15432 -U gaussdb -Atc "select datname from pg_database" 2>&1' | head
