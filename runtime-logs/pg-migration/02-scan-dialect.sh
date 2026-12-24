#!/usr/bin/env bash
# @description 统计含 MySQL 方言的 Mapper XML 文件（避免 PowerShell 转义问题）
set -uo pipefail
cd /mnt/d/work/IdeaProjects/car-monit-backend-new || exit 1
find . -path ./runtime-logs -prune -o -name '*Mapper.xml' -print > /tmp/mappers.txt
echo "Mapper XML 总数: $(wc -l < /tmp/mappers.txt)"
echo
for kw in IFNULL DATE_FORMAT GROUP_CONCAT UNIX_TIMESTAMP STR_TO_DATE SUBSTRING_INDEX "ON DUPLICATE KEY" "REPLACE INTO" "LIMIT "; do
  n=$(grep -lF "$kw" $(cat /tmp/mappers.txt) 2>/dev/null | wc -l)
  printf '  %-20s %s\n' "$kw" "$n"
done
echo
grep -lEi 'IFNULL|DATE_FORMAT|GROUP_CONCAT|UNIX_TIMESTAMP|STR_TO_DATE|SUBSTRING_INDEX|ON DUPLICATE KEY|REPLACE INTO|LIMIT ' $(cat /tmp/mappers.txt) > /tmp/dialect.txt
echo "含任一方言的 XML 数: $(wc -l < /tmp/dialect.txt)"
echo "--- 清单 ---"
cat /tmp/dialect.txt
