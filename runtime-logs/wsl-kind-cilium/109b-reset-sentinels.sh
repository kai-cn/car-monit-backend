#!/usr/bin/env bash
# @description 用 IP 跟踪主库的新版 Sentinel 配置重建 3 个哨兵，并等待集群收敛到健康主从
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/109b-reset-sentinels.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s

echo "===== 1. ensure redis-ha pods converge (deterministic bootstrap) ====="
# 重置数据层：删除两个 Pod 让启动脚本重新按 Sentinel 主库/角色对齐（数据在 PVC，不影响持久化）
kubectl --context "$CTX" -n "$NS" delete statefulset redis-sentinel --ignore-not-found 2>&1
sleep 3
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel' || true

# 当前可能存在双 master 竞争：先清空两个 redis 角色再重建 —— 先删 pod，暂停 sentinel，再按 PVC 数据恢复主从
kubectl --context "$CTX" -n "$NS" delete pod redis-ha-0 redis-ha-1 --force --grace-period=0 2>&1
sleep 3
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod/redis-ha-0 --timeout=120s 2>&1
# 临时把 redis-ha-0 定为 master（若它自己没起来为主）
role0=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r')
echo "redis-ha-0 role after boot=$role0"

echo "===== 2. apply sentinel with IP-based monitor ====="
kubectl --context "$CTX" apply -f "$BASE/21b-redis-sentinel.yaml" 2>&1
kubectl --context "$CTX" -n "$NS" rollout status statefulset/redis-sentinel --timeout=120s 2>&1
sleep 10

echo "===== 3. sentinel & replication state ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL get-master-addr-by-name car-monit-master 2>&1 | tr -d '\r'
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL ckquorum car-monit-master 2>&1 | tr -d '\r'
for p in redis-ha-0 redis-ha-1; do
  echo "$p role=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r') ip=$(kubectl --context "$CTX" -n "$NS" get pod "$p" -o jsonpath='{.status.podIP}')"
done
echo "redis-ha-0 -p 6379 sentinel log grep:"; kubectl --context "$CTX" -n "$NS" logs redis-sentinel-0 2>&1 | grep -E 'sentinel-start|monitor|slave|replica' | tail -6
