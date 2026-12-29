#!/usr/bin/env bash
set -uo pipefail
B=/mnt/d/work/IdeaProjects/car-monit-backend-new
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== api SecurityConfig ==="
sed -n '1,260p' "$A/pro-business-api/src/main/java/com/ruoyi/base/auth/SecurityConfig.java"
echo "=== api JwtAuthenticationFilter ==="
sed -n '1,220p' "$A/pro-business-api/src/main/java/com/ruoyi/base/auth/JwtAuthenticationFilter.java"
echo "=== api auth config yml ==="
grep -n -A80 -E '^  auth:|traffic:|security:' "$A/pro-business-api/src/main/resources/application.yml" | head -120
echo "=== backend TrafficApiHttpClient 90-220 ==="
sed -n '90,230p' "$B/ruoyi-system/src/main/java/com/ruoyi/integration/api/TrafficApiHttpClient.java"
