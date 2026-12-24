#!/usr/bin/env bash
# @description 二次扫描：大小写不敏感地找剩余 MySQL 函数，并检查 p6spy/分表相关配置
set -uo pipefail
cd /mnt/d/work/IdeaProjects/car-monit-backend-new || exit 1
FILES=$(find ruoyi-admin/src ruoyi-system/src ruoyi-quartz/src ruoyi-generator/src ruoyi-framework/src -name '*.xml' -o -name '*.java' | grep -v '/target/')
for kw in date_add date_sub last_day find_in_set concat_ws date_format ifnull group_concat str_to_date timestampdiff curdate unix_timestamp "day(" "month(" "year(" "group by" "order by" ; do
  n=$(grep -rlic -- "$kw" $FILES 2>/dev/null | wc -l)
  [ "$n" = "0" ] && continue
  echo "########## $kw  (files=$n)"
  grep -rniF -- "$kw" $FILES 2>/dev/null | sed 's/^\(.\{200\}\).*/\1.../' | head -12
done
