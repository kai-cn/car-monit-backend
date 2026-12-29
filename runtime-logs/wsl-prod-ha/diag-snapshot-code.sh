#!/usr/bin/env bash
set -uo pipefail
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== controller 1-170 ==="
sed -n '1,170p' "$A/pro-business-api/src/main/java/com/ruoyi/base/controller/OdsRtSzdnSnapshotFlowAddcodeController.java"
echo "=== service impl list ==="
grep -rn -n -E 'selectOdsRtSzdnSnapshotFlowAddcodeList|list\(' "$A/pro-business-api/src/main/java/com/ruoyi/base/service/impl/OdsRtSzdnSnapshotFlowAddcodeServiceImpl.java" | head -20
sed -n '1,220p' "$A/pro-business-api/src/main/java/com/ruoyi/base/service/impl/OdsRtSzdnSnapshotFlowAddcodeServiceImpl.java" | head -180
echo "=== mapper xml query ==="
grep -rn -A80 'id="selectOdsRtSzdnSnapshotFlowAddcodeList"' "$A/pro-business-api/src/main/resources" | head -100
