#!/usr/bin/env bash
# @description 精确对比 MySQL8(3307) 与 MySQL9(3308) 的 carmonitdb 每表行数，验证迁移无数据丢失。
#              information_schema.table_rows 为估算值，故动态生成逐表 COUNT(*) 查询取精确行数。
# @author Tencent Hunyuan Hy
# @date 2026-12-16 16:27:00
# @usage bash runtime-logs/mysql9-rowcount-compare.sh
# @dependencies mysql8.0 与 mysql97 容器均运行中且含 carmonitdb
# @sideEffect 在 runtime-logs 生成 rowcount-mysql8.txt / rowcount-mysql9.txt / rowcount-diff.txt
set -uo pipefail
DIR="/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs"
SRC="$DIR/rowcount-mysql8.txt"
DST="$DIR/rowcount-mysql9.txt"
DIFF="$DIR/rowcount-diff.txt"
SQLGEN="$DIR/.rowcount-gen.sql"

# NOTE: GROUP_CONCAT 长度上限默认 1024，90 张表拼接会截断，故调大到 1MB；
#       每个 UNION ALL 分支都要带 SELECT，否则只有首表被查询。
docker exec -i mysql8.0 mysql -uroot -proot -N -e \
  "SET SESSION group_concat_max_len=1048576; SELECT CONCAT(GROUP_CONCAT(CONCAT('SELECT ''',table_name,''' AS t, COUNT(*) AS n FROM \`',table_name,'\`') SEPARATOR ' UNION ALL '), ' ORDER BY t;') FROM information_schema.tables WHERE table_schema='carmonitdb' AND table_type='BASE TABLE' ORDER BY table_name;" 2>/dev/null > "$SQLGEN"

docker exec -i mysql8.0 mysql -uroot -proot -D carmonitdb -N < "$SQLGEN" 2>/dev/null | sort > "$SRC"
docker exec -i mysql97 mysql -uroot -proot -h127.0.0.1 -P3308 -D carmonitdb -N < "$SQLGEN" 2>/dev/null | sort > "$DST"

echo "MYSQL8 tables=$(wc -l < "$SRC")  MYSQL9 tables=$(wc -l < "$DST")"
if diff -u "$SRC" "$DST" > "$DIFF" 2>&1; then
  echo "ROWCOUNTS_IDENTICAL (diff empty)"
  # NOTE: 全表行数相同不代表每行内容相同，仅证明行数一致。
  awk '{s+=$NF} END{print "TOTAL_ROWS="s}' "$DST"
else
  echo "ROWCOUNTS_DIFFER:"
  head -60 "$DIFF"
fi
