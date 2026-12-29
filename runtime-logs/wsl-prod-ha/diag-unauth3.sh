#!/usr/bin/env bash
set -uo pipefail
B=/mnt/d/work/IdeaProjects/car-monit-backend-new
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== backend TrafficApiHttpClient head ==="
sed -n '1,140p' "$B/ruoyi-system/src/main/java/com/ruoyi/integration/api/TrafficApiHttpClient.java"
echo "=== backend TrafficApiClient error mapping ==="
sed -n '660,760p' "$B/ruoyi-system/src/main/java/com/ruoyi/integration/api/TrafficApiClient.java"
echo "=== backend ApplicationConfig full ==="
sed -n '1,120p' "$B/ruoyi-framework/src/main/java/com/ruoyi/framework/config/ApplicationConfig.java"
echo "=== api SecurityConfig ==="
cat "$A/pro-business-api/src/main/java/com/ruoyi/base/auth/SecurityConfig.java"
echo "=== api InternalEndpointGuardConfig ==="
cat "$A/pro-business-api/src/main/java/com/ruoyi/base/config/InternalEndpointGuardConfig.java"
