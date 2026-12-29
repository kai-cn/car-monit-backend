#!/usr/bin/env bash
# @description 列出 mysql8.0 中待迁移的全部业务库（排除系统库），写入 all-db-list.txt。
# @author Tencent Hunyuan Hy
# @date 2026-12-16 16:40:00
# @usage bash runtime-logs/mysql-all-list-dbs.sh
# @dependencies mysql8.0 容器运行中
# @sideEffect 生成 runtime-logs/all-db-list.txt
set -uo pipefail
DIR="/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs"
LIST="$DIR/all-db-list.txt"
# NOTE: information_schema/mysql/performance_schema/sys 为系统库，不迁移；认证账号在目标实例重建。
docker exec -i mysql8.0 mysql -uroot -proot -N -e \
  "SELECT schema_name FROM information_schema.schemata WHERE schema_name NOT IN ('information_schema','mysql','performance_schema','sys') ORDER BY schema_name;" \
  2>/dev/null | grep -v '^$' > "$LIST"
echo "TOTAL_DBS=$(wc -l < "$LIST")"
cat "$LIST"
