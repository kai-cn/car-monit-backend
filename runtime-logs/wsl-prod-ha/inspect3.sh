#!/usr/bin/env bash
set -uo pipefail
ROOT_A=/mnt/d/work/IdeaProjects/car-monit-api
ROOT_B=/mnt/d/work/IdeaProjects/car-monit-backend-new
echo "=== search pg18/cmt-pg18 usage in repos (excluding target/node_modules) ==="
grep -rn --include='*.sh' --include='*.yml' --include='*.yaml' --include='*.md' --include='*.properties' -E '5433|cmt-pg18|SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_URL|PG18' "$ROOT_A" "$ROOT_B/runtime-logs" "$ROOT_B/docs" 2>/dev/null | grep -v '/target/' | head -80
echo "=== api-local.log head/tail ==="
head -n 60 "$ROOT_A/runtime-logs/api-local.log" 2>/dev/null
echo ...
tail -n 40 "$ROOT_A/runtime-logs/api-local.log" 2>/dev/null
echo "=== backend log exists? ==="
ls -la "$ROOT_B/runtime-logs/" | grep -E 'backend|local' | head -20
echo "=== backend-local.log tail ==="
tail -n 40 "$ROOT_B/runtime-logs/backend-local.log" 2>/dev/null
echo "=== api poms ==="
sed -n '1,220p' "$ROOT_A/pom.xml"
echo "=== api pro-business-api pom ==="
sed -n '1,260p' "$ROOT_A/pro-business-api/pom.xml"
