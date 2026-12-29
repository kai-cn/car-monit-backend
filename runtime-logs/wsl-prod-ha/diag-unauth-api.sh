#!/usr/bin/env bash
set -uo pipefail
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== api internal token / unauthorized ==="
grep -rn -E 'X-Internal-Token|TRAFFIC_INTERNAL_TOKEN|traffic.internal|数据服务暂不可用|UNAUTHORIZED' "$A/pro-business-api/src/main" "$A/pro-base-common/src/main" --include='*.java' --include='*.yml' | head -60
echo "=== api snapshotflow / feerecords mappings ==="
grep -rn -E 'snapshotflow|feerecords|api/v1/unified' "$A/pro-business-api/src/main/java" --include='*.java' | head -40
