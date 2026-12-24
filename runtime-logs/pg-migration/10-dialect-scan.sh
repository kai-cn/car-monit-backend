#!/usr/bin/env bash
# @description 精确列出 Mapper XML / Java 中 PostgreSQL 不兼容的 MySQL 专有语法
set -uo pipefail
cd /mnt/d/work/IdeaProjects/car-monit-backend-new || exit 1
FILES=$(find ruoyi-admin/src ruoyi-system/src ruoyi-quartz/src ruoyi-generator/src ruoyi-framework/src -name '*.xml' -o -name '*.java' | grep -v '/target/')
for kw in IFNULL DATE_FORMAT GROUP_CONCAT STR_TO_DATE UNIX_TIMESTAMP FROM_UNIXTIME SUBSTRING_INDEX TIMESTAMPDIFF DATEDIFF DATE_ADD DATE_SUB LOCATE REGEXP RLIKE JSON_EXTRACT JSON_UNQUOTE "AS UNSIGNED" "AS SIGNED" CURDATE SYSDATE "NOW()" "IF(" "INSTR(" "LIMIT "; do
  echo "########## $kw"
  grep -nF "$kw" $FILES 2>/dev/null | sed 's/^\(.\{240\}\).*/\1.../' | head -25
done
