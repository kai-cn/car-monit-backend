#!/usr/bin/env bash
set -uo pipefail
docker exec mysql8.0 mysql -uroot -proot -N -e "select config_id,config_name,config_key,config_value from carmonitdb.sys_config where config_key like 'wsl_e2e_%'" 2>/dev/null
echo "---backend log tail---"
grep -a -n -E 'config|删除|DELETE' /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-prod.log | tail -30 | cut -c1-220
