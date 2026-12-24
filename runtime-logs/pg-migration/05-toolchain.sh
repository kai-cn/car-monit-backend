#!/usr/bin/env bash
# @description 检查 WSL 内迁移工具链：python3、pg 驱动、pgloader、mvn、java
set -uo pipefail
echo "== python3 =="
python3 -V 2>&1
echo "== pymysql =="
python3 -c "import pymysql; print('pymysql', pymysql.__version__)" 2>&1 | tail -1
echo "== psycopg2 =="
python3 -c "import psycopg2; print('psycopg2', psycopg2.__version__)" 2>&1 | tail -1
echo "== pgloader =="
command -v pgloader || echo "无 pgloader"
echo "== mysql client(host) =="
command -v mysql || echo "无 mysql 客户端"
echo "== psql client(host) =="
command -v psql || echo "无 psql 客户端"
echo "== java/mvn =="
java -version 2>&1 | head -1
mvn -v 2>&1 | head -1
echo "== 反引号 Occurs in mapper xml =="
cd /mnt/d/work/IdeaProjects/car-monit-backend-new || exit 1
grep -rl '`' --include='*Mapper.xml' ruoyi-system/src ruoyi-quartz/src ruoyi-generator/src ruoyi-admin/src 2>/dev/null | head -20
echo "count=$(grep -rl '`' --include='*Mapper.xml' ruoyi-system/src ruoyi-quartz/src ruoyi-generator/src ruoyi-admin/src 2>/dev/null | wc -l)"
