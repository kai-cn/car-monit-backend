#!/usr/bin/env bash
# @description 验证 nginx+keepalived 高可用：停止当前 MASTER 节点 nginx，确认 VIP 漂移到备节点且
#              VIP 页面仍返回 200；恢复 nginx 后确认 VIP 抢占回原主节点（preempt_delay 3s）。
# @author Tencent Hunyuan Hy
# @date 2026-12-22 11:00:00
# @usage bash failover-test.sh
# @dependencies front-new-nginx-ha1/ha2 容器运行中
# @sideEffect 短暂停止并重新启动主节点容器内 nginx 进程（容器本身不重启）
set -euo pipefail

VIP=172.30.50.100
NODES=(front-new-nginx-ha1 front-new-nginx-ha2)

has_vip() {
  docker exec "$1" ip -4 addr show eth0 | grep -q "$VIP"
}

who_has_vip() {
  for n in "${NODES[@]}"; do
    if has_vip "$n"; then echo "$n"; return 0; fi
  done
  return 1
}

echo "[1] 初始状态"
MASTER="$(who_has_vip)" || { echo "未发现 VIP 持有节点" >&2; exit 1; }
OTHER=""
for n in "${NODES[@]}"; do [ "$n" = "$MASTER" ] || OTHER="$n"; done
echo "MASTER=$MASTER OTHER=$OTHER"
code=$(curl -sS -m 5 -o /dev/null -w '%{http_code}' "http://$VIP/healthz" || true)
echo "初始 VIP /healthz -> $code"
[ "$code" = "200" ] || { echo "初始访问失败" >&2; exit 1; }

echo "[2] 模拟 $MASTER 节点 nginx 故障（nginx -s stop，keepalived 保持运行）"
docker exec "$MASTER" nginx -s stop >/dev/null 2>&1 || true

NEW_MASTER=""
for i in $(seq 1 15); do
  sleep 1
  if has_vip "$OTHER"; then NEW_MASTER="$OTHER"; break; fi
done
if [ -z "$NEW_MASTER" ]; then
  echo "VIP 未漂移，失败日志：" >&2
  docker logs --tail 30 "$MASTER" >&2 || true
  exit 1
fi
echo "VIP 已漂移到 $NEW_MASTER（耗时约 ${i}s）"
code=$(curl -sS -m 5 -o /dev/null -w '%{http_code}' "http://$VIP/healthz" || true)
echo "漂移后 VIP /healthz -> $code"
[ "$code" = "200" ] || { echo "漂移后 VIP 不可用" >&2; exit 1; }

echo "[3] 恢复 $MASTER 节点 nginx"
docker exec "$MASTER" nginx >/dev/null 2>&1
BACK=""
for i in $(seq 1 20); do
  sleep 1
  if has_vip "$MASTER"; then BACK="$MASTER"; break; fi
done
if [ -z "$BACK" ]; then
  echo "VIP 未抢占回 $MASTER" >&2
  exit 1
fi
echo "VIP 已回切到 $MASTER（耗时约 ${i}s）"
code=$(curl -sS -m 5 -o /dev/null -w '%{http_code}' "http://$VIP/healthz" || true)
echo "恢复后 VIP /healthz -> $code"
[ "$code" = "200" ] || { echo "恢复后 VIP 不可用" >&2; exit 1; }
echo "PASS: nginx+keepalived VIP 漂移与回切验证通过"
