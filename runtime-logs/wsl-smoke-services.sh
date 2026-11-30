#!/usr/bin/env bash
# @description 对 WSL 本地 backend(9989)/api(9902) 做轻量冒烟验证：端点 HTTP 状态、
#              登录返回码、依赖服务端口。每条命令带短超时，避免长命令触发 WSL/工具会话超时。
# @author Tencent Hunyuan Hy
# @date 2026-11-30 19:27:00
# @usage bash runtime-logs/wsl-smoke-services.sh
# @dependencies curl；backend/api 已启动
set -uo pipefail

B=http://127.0.0.1:9989
echo "=== backend 端点 ==="
for ep in /captchaImage /getInfo /system/user/list /monitor/online/list; do
  code=$(timeout 8 curl -sS -o /dev/null -w '%{http_code}' "$B$ep" 2>/dev/null)
  echo "$ep=$code"
done

echo "=== backend 登录 ==="
resp=$(timeout 10 curl -sS -X POST "$B/login" -H 'Content-Type: application/json' \
  -d '{"username":"admin","password":"admin123","code":"","uuid":""}' 2>/dev/null)
echo "$resp" | head -c 300
echo

echo "=== api 端点 ==="
for ep in / /health /base/vehicleweight/list; do
  code=$(timeout 8 curl -sS -o /dev/null -w '%{http_code}' "http://127.0.0.1:9902$ep" 2>/dev/null)
  echo "$ep=$code"
done

echo "=== 依赖端口 ==="
for p in 3307 5432 6379 9092 9200; do
  timeout 2 bash -c "</dev/tcp/127.0.0.1/$p" >/dev/null 2>&1 && echo "$p=OPEN" || echo "$p=closed"
done
