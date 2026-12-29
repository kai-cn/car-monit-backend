#!/usr/bin/env bash
set -uo pipefail
B=/mnt/d/work/IdeaProjects/car-monit-backend-new
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== TrafficApiHttpClient 50-130 ==="
sed -n '50,130p' "$B/ruoyi-system/src/main/java/com/ruoyi/integration/api/TrafficApiHttpClient.java"
echo "=== application.yml 195-245 ==="
sed -n '195,245p' "$A/pro-business-api/src/main/resources/application.yml"
echo "=== backend Authorization/Bearer usage ==="
grep -rn -E 'Authorization|Bearer |OAuth2|Jwt|portal' "$B/ruoyi-system/src/main/java/com/ruoyi/integration" "$B/ruoyi-framework/src/main/java" "$B/ruoyi-admin/src/main/java" | grep -v target | head -40
echo "=== api JwtAuthenticationFilter 1-160 ==="
sed -n '1,160p' "$A/pro-business-api/src/main/java/com/ruoyi/base/auth/JwtAuthenticationFilter.java"
