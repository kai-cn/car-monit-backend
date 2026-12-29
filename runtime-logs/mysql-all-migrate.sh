#!/usr/bin/env bash
# @description 将 mysql8.0 的全部业务库逻辑迁移到 mysql97(9.7.4.1)：逐库 dump/import，记录每库成败与耗时。
#             使用 --databases 让 dump 自带 CREATE DATABASE/USE，规避"NO DATABASE SELECTED"问题；
#             库名含点(admin.net)或横线(ruoyi-vue-pro)，--databases 参数本身由 mysql 客户端正确转义。
# @author Tencent Hunyuan Hy
# @date 2026-12-16 16:42:00
# @usage bash runtime-logs/mysql-all-migrate.sh
# @dependencies mysql8.0 与 mysql97 容器均运行；all-db-list.txt 已生成
# @sideEffect 生成 mysql-dumps/*.sql 与 mysql-all-migrate-result.tsv；覆盖目标同名库
set -uo pipefail
DIR="/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs"
LIST="$DIR/all-db-list.txt"
DUMP_DIR="$DIR/mysql-dumps"
RESULT="$DIR/mysql-all-migrate-result.tsv"
mkdir -p "$DUMP_DIR"
printf 'DB\tEXPORT_RC\tIMPORT_RC\tDUMP_BYTES\tELAPSED_S\n' > "$RESULT"

while IFS= read -r db; do
  [ -z "$db" ] && continue
  t0=$(date +%s)
  dump="$DUMP_DIR/${db}.sql"
  # NOTE: --databases 会携带 CREATE DATABASE IF NOT EXISTS 与 USE，导入无需 -D。
  docker exec mysql8.0 mysqldump -uroot -proot --single-transaction \
    --routines --triggers --events --set-gtid-purged=OFF \
    --default-character-set=utf8mb4 --databases "$db" > "$dump" 2>/dev/null
  erc=$?
  irc=NA
  if [ "$erc" -eq 0 ]; then
    docker exec -i mysql97 mysql -uroot -proot -h127.0.0.1 -P3308 \
      --default-character-set=utf8mb4 < "$dump" >/dev/null 2>>"$DUMP_DIR/import-errors.log"
    irc=$?
  fi
  t1=$(date +%s)
  sz=$(wc -c < "$dump")
  printf '%s\t%s\t%s\t%s\t%s\n' "$db" "$erc" "$irc" "$sz" "$((t1-t0))" >> "$RESULT"
  echo "DONE $db export=$erc import=$irc size=$sz elapsed=$((t1-t0))s"
done < "$LIST"

echo "=== RESULT ==="
cat "$RESULT"
