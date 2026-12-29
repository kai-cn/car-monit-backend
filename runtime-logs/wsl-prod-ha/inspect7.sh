#!/usr/bin/env bash
set -uo pipefail
ROOT_B=/mnt/d/work/IdeaProjects/car-monit-backend-new
ROOT_A=/mnt/d/work/IdeaProjects/car-monit-api
echo "=== TokenService ==="
sed -n '25,110p' "$ROOT_B/ruoyi-framework/src/main/java/com/ruoyi/framework/web/service/TokenService.java"
echo "=== Export secret validator ==="
grep -rn -E 'EXPORT_DOWNLOAD_SECRET|export.download.secret|IllegalStateException|secret' "$ROOT_A/pro-business-api/src/main/java" --include='*.java' | grep -i -E 'export|secret|valid' | head -30
echo "=== backend suspicious / export secret ==="
grep -rn -E 'suspicious-sync|suspiciousSync|EXPORT_DOWNLOAD_SECRET|export.download.secret' "$ROOT_B/ruoyi-admin/src/main/java" "$ROOT_B/ruoyi-framework/src/main/java" "$ROOT_B/ruoyi-system/src/main/java" "$ROOT_B/ruoyi-common/src/main/java" 2>/dev/null | head -30
echo "=== api suspicious secret usage ==="
grep -rn -E 'suspicious-sync|suspiciousSync|SUSPICIOUS' "$ROOT_A/pro-business-api/src/main/java" | head -20
echo "=== mysql network ==="
docker inspect mysql8.0 --format '{{.HostConfig.NetworkMode}} {{json .Config.Env}}' | head -c 800; echo
echo "=== api jar manifest start class ==="
unzip -p "$ROOT_A/pro-business-api/target/pro-business-api-1.0.jar" META-INF/MANIFEST.MF | head -10
echo "=== env dir ==="
ls -la /srv/env 2>/dev/null || true
