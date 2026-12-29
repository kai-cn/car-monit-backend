#!/usr/bin/env bash
set -uo pipefail
B=/mnt/d/work/IdeaProjects/car-monit-backend-new
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== backend ApplicationConfig token ==="
sed -n '35,90p' "$B/ruoyi-framework/src/main/java/com/ruoyi/framework/config/ApplicationConfig.java"
echo "=== backend ApiClientException / traffic client ==="
grep -rn -E 'UNAUTHORIZED|Authorization|X-Internal-Token|/base/snapshotflow|snapshotflow/list' "$B/ruoyi-system/src/main/java" "$B/ruoyi-framework/src/main/java" "$B/ruoyi-admin/src/main/java" | grep -v target | head -60
echo "=== api InternalEndpointGuardConfig ==="
sed -n '1,180p' "$A/pro-business-api/src/main/java/com/ruoyi/base/config/InternalEndpointGuardConfig.java"
echo "=== api SecurityConfig ==="
sed -n '1,180p' "$A/pro-business-api/src/main/java/com/ruoyi/base/auth/SecurityConfig.java"
echo "=== api snapshot controller mapping ==="
sed -n '35,110p' "$A/pro-business-api/src/main/java/com/ruoyi/base/controller/OdsRtSzdnSnapshotFlowAddcodeController.java"
