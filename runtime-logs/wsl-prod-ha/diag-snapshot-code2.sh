#!/usr/bin/env bash
set -uo pipefail
A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== controller listLegacy ==="
sed -n '110,260p' "$A/pro-business-api/src/main/java/com/ruoyi/base/controller/OdsRtSzdnSnapshotFlowAddcodeController.java"
echo "=== mapper xml files ==="
find "$A/pro-business-api/src/main" -iname '*SnapshotFlow*Mapper*.xml' -o -iname '*SnapshotFlow*.xml' | head -10
echo "=== mapper select list ==="
f=$(find "$A/pro-business-api/src/main" -iname 'OdsRtSzdnSnapshotFlowAddcodeMapper.xml' | head -1); echo "FILE=$f"; grep -n -A120 'id="selectOdsRtSzdnSnapshotFlowAddcodeList"' "$f" | head -140
