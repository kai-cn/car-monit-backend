#!/usr/bin/env bash
# @description 诊断 Sentinel 未完成故障切换原因：查看 master/replicas 状态字段、各哨兵日志与 redis-ha-1 复制状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/110-diag-redis-sentinel.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. pods & roles ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'

echo "===== 2. sentinel-0 master details ====="
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL master car-monit-master 2>&1 | tr -d '\r' | paste - - | head -30

echo "===== 3. sentinel-0 logs tail ====="
kubectl --context "$CTX" -n "$NS" logs redis-sentinel-0 --tail=80 2>&1 | tr -d '\r' | tail -45

echo "===== 4. sentinel-1 logs tail ====="
kubectl --context "$CTX" -n "$NS" logs redis-sentinel-1 --tail=40 2>&1 | tr -d '\r' | tail -30

echo "===== 5. redis-ha-1 logs tail ====="
kubectl --context "$CTX" -n "$NS" logs redis-ha-1 --tail=40 2>&1 | tr -d '\r' | tail -30

echo "===== 6. redis-ha-0 logs tail (current) ====="
kubectl --context "$CTX" -n "$NS" logs redis-ha-0 --tail=20 2>&1 | tr -d '\r' | tail -12
