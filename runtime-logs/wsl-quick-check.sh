#!/usr/bin/env bash
# @description 快速检查 WSL 本地全链路服务状态（容器、原生中间件、Java 服务、端口、内存），
#              每条命令都设短超时，避免长等待触发工具/WSL 会话超时。
# @author Tencent Hunyuan Hy
# @date 2026-11-30 19:22:30
# @usage bash runtime-logs/wsl-quick-check.sh
# @dependencies docker、curl、/proc/net/tcp
set -uo pipefail

echo "=== WSL ==="
uptime
echo "=== 内存 ==="
free -h | head -2
echo "=== 容器 ==="
timeout 8 docker ps --format '{{.Names}}\t{{.Status}}' 2>&1 | head -8
echo "=== Java 服务 ==="
ps -eo pid,args 2>/dev/null | grep -E 'ruoyi-admin|pro-business-api' | grep -v grep | head -4 | cut -c1-120
echo "=== 端口 ==="
for p in 3307 5432 5433 6379 9092 9200 15432 1883 9989 9902; do
  if timeout 2 bash -c "</dev/tcp/127.0.0.1/$p" >/dev/null 2>&1; then
    echo "$p=OPEN"
  else
    echo "$p=closed"
  fi
done
echo "=== HTTP ==="
for p in 9989 9902; do
  code=$(timeout 6 curl -sS -o /dev/null -w '%{http_code}' "http://127.0.0.1:$p/" 2>/dev/null)
  echo "$p-http=$code"
done
