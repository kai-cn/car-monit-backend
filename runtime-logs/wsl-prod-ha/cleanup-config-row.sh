#!/usr/bin/env bash
set -euo pipefail
docker exec mysql8.0 mysql -uroot -proot -e "delete from carmonitdb.sys_config where config_key like 'wsl_e2e_%'" 2>/dev/null || true
dockercount=$(docker exec mysql8.0 mysql -uroot -proot -N -e "select count(*) from carmonitdb.sys_config where config_key like 'wsl_e2e_%'" 2>/dev/null)
echo "remaining wsl_e2e config rows: $dockercount"
