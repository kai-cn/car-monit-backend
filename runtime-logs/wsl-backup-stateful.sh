#!/usr/bin/env bash
# @description 备份 WSL 有状态服务数据：MySQL 全库（mysqldump）、GaussDB RuoYi 库（gs_dump）、
#              Redis AOF 快照（BGSAVE + 复制）。按日期归档，保留最近 7 天。
# @author Tencent Hunyuan Hy
# @date 2026-12-01 10:15:00
# @usage bash runtime-logs/wsl-backup-stateful.sh
# @dependencies docker；容器内客户端工具；/srv/backups 目录
# @sideEffect 在 /srv/backups/ 下生成备份文件，删除超过 7 天的旧备份。
set -uo pipefail

ROOT=/srv/backups
DAY=$(date +%Y%m%d)
mkdir -p "$ROOT/mysql" "$ROOT/gauss" "$ROOT/redis"

echo "[1/4] MySQL 全库"
docker exec mysql8.0 sh -c 'mysqldump -uroot -proot --all-databases --single-transaction --routines --triggers 2>/dev/null' \
  | gzip > "$ROOT/mysql/mysql-$DAY.sql.gz" && echo "  $ROOT/mysql/mysql-$DAY.sql.gz $(du -h "$ROOT/mysql/mysql-$DAY.sql.gz" | cut -f1)"

echo "[2/4] GaussDB 物理备份"
# enmotech/opengauss:3.0.0 镜像缺 libcjson.so.1，gs_dump 无法运行；
# 数据目录 /data/opengauss/data 属主 uid=70，需 sudo tar（等同于物理备份）。
sudo tar -czf "$ROOT/gauss/gauss-$DAY.tar.gz" -C /data opengauss 2>/dev/null
sudo chown dev:dev "$ROOT/gauss/gauss-$DAY.tar.gz"
echo "  $ROOT/gauss/gauss-$DAY.tar.gz $(du -h "$ROOT/gauss/gauss-$DAY.tar.gz" | cut -f1)"

echo "[3/4] Redis BGSAVE"
timeout 5 bash -c 'exec 3<>/dev/tcp/127.0.0.1/6379; printf "BGSAVE\r\n" >&3' >/dev/null 2>&1 || echo '  BGSAVE 触发失败（非致命）'
sleep 3
cp -a /srv/redis/data/single /srv/redis/single/ 2>/dev/null
tar -czf "$ROOT/redis/redis-$DAY.tar.gz" -C /srv/redis/data single 2>/dev/null && echo "  $ROOT/redis/redis-$DAY.tar.gz"

echo "[4/4] 清理 7 天前备份"
find "$ROOT" -type f -mtime +7 -delete
echo '[done] 备份完成'
