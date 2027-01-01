#!/usr/bin/env bash
# @description 修复 sentinel-start.sh 的 set -u 未定义变量后重启 sentinel 并验证哨兵发现主从（主机名寻址）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 00:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/121-restart-sentinels.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s

kubectl --context "$CTX" apply -f "$BASE/21b-redis-sentinel.yaml" 2>&1 | tail -2
kubectl --context "$CTX" -n "$NS" delete pod -l app=redis-sentinel --force --grace-period=0 2>&1
kubectl --context "$CTX" -n "$NS" rollout status statefulset/redis-sentinel --timeout=120s 2>&1 | tail -1
sleep 12
S="kubectl --context $CTX -n $NS exec redis-sentinel-0 -- redis-cli -p 26379"
echo "--- sentinel master ---"
$S SENTINEL get-master-addr-by-name car-monit-master 2>&1 | tr -d '\r' | paste -sd' '
$S SENTINEL ckquorum car-monit-master 2>&1 | tr -d '\r'
$S SENTINEL master car-monit-master 2>&1 | tr -d '\r' | paste - - | grep -E '^(ip|port|num-slaves|flags)' || true
echo "--- sentinel replicas ---"
$S SENTINEL replicas car-monit-master 2>&1 | tr -d '\r' | paste -sd' ' | sed 's/name/\nname/g' | cut -c1-200
echo "--- pods ---"
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
