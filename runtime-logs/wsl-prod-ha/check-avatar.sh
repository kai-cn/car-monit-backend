#!/usr/bin/env bash
set -uo pipefail
find /mnt/d/work/IdeaProjects/car-monit-backend-new /srv /home/dev -name 'blob_20251204100516A002.jpeg' 2>/dev/null | head
echo "---mysql avatar---"
docker exec mysql8.0 mysql -uroot -proot -N -e "select user_id,user_name,avatar from carmonitdb.sys_user where user_name='admin'" 2>/dev/null
echo "---profile dir---"
ls -la /srv/car-monit/uploadPath 2>/dev/null
echo "---backend profile config---"
grep -a -E 'profile|ruoyi.profile|上传|upload' /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log | head -5
