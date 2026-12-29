#!/usr/bin/env bash
set -uo pipefail
B=/mnt/d/work/IdeaProjects/car-monit-backend-new
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== backend 数据服务暂不可用 / UNAUTHORIZED ==="
grep -rn -E '数据服务暂不可用|UNAUTHORIZED|X-Internal-Token|TRAFFIC_API_INTERNAL_TOKEN|traffic.internal' "$B" --include='*.java' --include='*.yml' | grep -v '/target/' | head -50
echo "=== backend FlowApiSupport ==="
sed -n '1,150p' "$B/ruoyi-admin/src/main/java/com/ruoyi/web/controller/base/FlowApiSupport.java"
echo "=== backend config traffic ==="
grep -n -A30 -E '^traffic:|traffic-api|api-internal|internal-token' "$B/ruoyi-admin/src/main/resources/application.yml" | head -80
