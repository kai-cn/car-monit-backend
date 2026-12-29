#!/usr/bin/env bash
set -uo pipefail
A=/mnt/d/work/IdeaProjects/car-monit-api
f="$A/pro-business-api/src/main/resources/mapper/OdsRtSzdnSnapshotFlowAddcodeMapper.xml"
[ -f "$f" ] || f=$(find "$A/pro-business-api/src/main" -iname 'OdsRtSzdnSnapshotFlowAddcodeMapper.xml' | head -1)
echo "=== xml 1-145 ==="
sed -n '1,145p' "$f"
echo "=== controller 200-330 ==="
sed -n '200,330p' "$A/pro-business-api/src/main/java/com/ruoyi/base/controller/OdsRtSzdnSnapshotFlowAddcodeController.java"
