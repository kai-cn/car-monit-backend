#!/usr/bin/env bash
set -uo pipefail
echo "=== jl_data01 tables ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select tablename from pg_tables where schemaname='jl_data01' order by 1"
echo "=== traffic public tables ==="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select tablename from pg_tables where schemaname='public'"
echo "=== api mapper tables ==="
grep -rhoE '(from|FROM|join|JOIN|into|INTO|update|UPDATE)[[:space:]]+[A-Za-z0-9_."]+' /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/src/main/resources --include='*.xml' 2>/dev/null | awk '{print $2}' | tr -d '"' | sort -u | head -120
echo "=== api log start lines ==="
grep -n -E 'Started |Hikari|Druid|datasource|jdbc:|PostgreSQL|openGauss|Error|Exception' /mnt/d/work/IdeaProjects/car-monit-api/runtime-logs/api-local.log 2>/dev/null | head -40
echo "=== setup.sh db vars ==="
sed -n '620,720p' /mnt/d/work/IdeaProjects/car-monit-api/setup_script/setup.sh
echo "=== api pom modules ==="
grep -n -E '<module>|<artifactId>|<packaging>' /mnt/d/work/IdeaProjects/car-monit-api/pom.xml | head -40
echo "=== api resources ==="
find /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/src/main/resources -maxdepth 3 -type f | head -50
