#!/usr/bin/env bash
# @description 验证全库迁移完整性：对比 MySQL8/9 库清单，逐库对比每表行数（精确 COUNT(*)）。
# @author Tencent Hunyuan Hy
# @date 2026-12-16 16:47:00
# @usage bash runtime-logs/mysql-all-verify.sh
# @dependencies mysql8.0 与 mysql97 均运行；all-db-list.txt
# @sideEffect 生成 runtime-logs/all-verify-result.txt 与 all-rowcount-diff.txt
set -uo pipefail
DIR="/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs"
LIST="$DIR/all-db-list.txt"
SQL="$DIR/mysql-all-list-dbs.sql"
RESULT="$DIR/all-verify-result.txt"
DIFFSUM="$DIR/all-rowcount-diff.txt"
GEN="$DIR/.all-rowcount-gen.sql"
: > "$RESULT"
: > "$DIFFSUM"
say() { echo "$*" | tee -a "$RESULT"; }

docker exec -i mysql8.0 mysql -uroot -proot -N < "$SQL" 2>/dev/null | grep -v '^$' | sort > "$DIR/.dbs8.txt"
docker exec -i mysql97 mysql -uroot -proot -h127.0.0.1 -P3308 -N < "$SQL" 2>/dev/null | grep -v '^$' | sort > "$DIR/.dbs9.txt"
say "=== DB LIST DIFF ==="
if diff -u "$DIR/.dbs8.txt" "$DIR/.dbs9.txt" > "$DIR/.dbs-diff.txt" 2>&1; then
  say "DB_LIST_IDENTICAL count=$(wc -l < "$DIR/.dbs9.txt")"
else
  say "DB_LIST_DIFFER:"; cat "$DIR/.dbs-diff.txt" | tee -a "$RESULT"
fi

say "=== PER-DB TABLE ROWCOUNTS ==="
# NOTE: 用 fd3 读取库清单，避免循环体内 docker exec -i 消耗 while 的 stdin 导致只处理首库。
while IFS= read -r db <&3; do
  [ -z "$db" ] && continue
  # NOTE: 动态生成该库所有基表的 COUNT(*) UNION，GROUP_CONCAT 需调大避免 430 表截断。
  docker exec -i mysql8.0 mysql -uroot -proot -N -e \
    "SET SESSION group_concat_max_len=1048576; SELECT CONCAT(GROUP_CONCAT(CONCAT('SELECT ''',table_name,''' AS t, COUNT(*) AS n FROM \`',table_name,'\`') SEPARATOR ' UNION ALL '), ' ORDER BY t;') FROM information_schema.tables WHERE table_schema='$db' AND table_type='BASE TABLE' ORDER BY table_name;" \
    < /dev/null 2>/dev/null > "$GEN"
  docker exec -i mysql8.0 mysql -uroot -proot -N -D "$db" < "$GEN" 2>/dev/null | sort > "$DIR/.rc8.txt"
  docker exec -i mysql97 mysql -uroot -proot -h127.0.0.1 -P3308 -N -D "$db" < "$GEN" 2>/dev/null | sort > "$DIR/.rc9.txt"
  n8=$(wc -l < "$DIR/.rc8.txt"); n9=$(wc -l < "$DIR/.rc9.txt")
  if [ "$n8" -eq 0 ]; then
    say "WARN $db no rows counted (SQL gen failed?)"
    continue
  fi
  if diff -u "$DIR/.rc8.txt" "$DIR/.rc9.txt" > "$DIR/.rc-diff.txt" 2>&1; then
    say "OK   $db tables=$n9 rows=$(awk '{s+=$NF} END{print s+0}' "$DIR/.rc9.txt")"
  else
    say "DIFF $db tables8=$n8 tables9=$n9"; cat "$DIR/.rc-diff.txt" | tee -a "$RESULT" >> "$DIFFSUM"
  fi
done 3< "$LIST"
say "=== DONE ==="
