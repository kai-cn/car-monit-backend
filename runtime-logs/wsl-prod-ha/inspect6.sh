#!/usr/bin/env bash
set -uo pipefail
ROOT_B=/mnt/d/work/IdeaProjects/car-monit-backend-new
echo "=== backend resources ==="
find "$ROOT_B/ruoyi-admin/src/main/resources" "$ROOT_B/ruoyi-framework/src/main/resources" -maxdepth 2 -type f | head -40
echo "=== dynamic datasource refs ==="
grep -rn --include='*.yml' --include='*.java' --include='*.properties' -E 'dynamic|DYNAMIC_DATASOURCE|datasource' "$ROOT_B/ruoyi-admin/src" "$ROOT_B/ruoyi-framework/src" "$ROOT_B/ruoyi-system/src" 2>/dev/null | head -40
echo "=== captcha redis key ==="
grep -rn -E 'captcha_codes|CAPTCHA_CODE_KEY' "$ROOT_B" --include='*.java' | head -10
echo "=== export secret validation / JWT ==="
grep -rn -E 'EXPORT_DOWNLOAD_SECRET|export.download.secret|JWT_SECRET|token.secret' "$ROOT_B" --include='*.java' --include='*.yml' | head -20
echo "=== mysql admin ==="
docker exec mysql8.0 mysql -uroot -proot -N -e "use carmonitdb; select user_id,user_name,nick_name,status,del_flag from sys_user where user_name='admin'; select count(*) from sys_user;" 2>&1 | head -10
echo "=== redis captcha sample ==="
docker exec redis-single redis-cli --scan --pattern '*captcha*' 2>&1 | head -5
echo "=== ES status ==="
curl -sS -m 5 http://127.0.0.1:9200/ | head -5
echo "=== kafka ==="
docker ps --format '{{.Names}} {{.Ports}}' | head -20
echo "=== backend jar build time/source ==="
stat -c '%y %s %n' "$ROOT_B/ruoyi-admin/target/ruoyi-admin.jar" 2>&1
cd "$ROOT_B" && git log -1 --format='%ci %h %s'
echo "=== api source times ==="
cd /mnt/d/work/IdeaProjects/car-monit-api && git log -1 --format='%ci %h %s'
find /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/src -type f -newermt '2026-11-30' | head -5
