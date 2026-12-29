#!/usr/bin/env bash
set -uo pipefail
B=/mnt/d/work/IdeaProjects/car-monit-backend-new
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== SecurityConfig 55-190 ==="
sed -n '55,190p' "$A/pro-business-api/src/main/java/com/ruoyi/base/auth/SecurityConfig.java"
echo "=== AuthProperties ==="
sed -n '1,220p' "$A/pro-business-api/src/main/java/com/ruoyi/base/auth/AuthProperties.java"
echo "=== application.yml 215-265 ==="
sed -n '215,265p' "$A/pro-business-api/src/main/resources/application.yml"
echo "=== TrafficApiHttpClient 120-280 ==="
sed -n '120,280p' "$B/ruoyi-system/src/main/java/com/ruoyi/integration/api/TrafficApiHttpClient.java"
