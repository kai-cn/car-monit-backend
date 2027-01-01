#!/usr/bin/env bash
# @description 查看 Sentinel 当前记录的副本列表（IP 是否随 Pod 重建更新），排查二次切换未提升原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/117-diag-sentinel-replicas.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. pods ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'

echo "===== 2. sentinel-0 master flags ====="
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL master car-monit-master 2>&1 | tr -d '\r' | paste - - | head -14

echo "===== 3. sentinel-0 replicas (ip/port/flags/link) ====="
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL replicas car-monit-master 2>&1 | tr -d '\r' | awk 'BEGIN{RS="\r?\n"} $0=="name"{n=$1} {if(prev=="ip")ip=$1; if(prev=="port")port=$1; if(prev=="flags")flags=$1; if(prev=="master-link-status")link=$1; prev=$1; if(n!=""){n=""}; } END{}' >/dev/null
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL replicas car-monit-master 2>&1 | tr -d '\r' | paste -sd' ' | sed 's/name/\nname/g' | cut -c1-220

echo "===== 4. sentinel-0 log tail (failover-related) ====="
kubectl --context "$CTX" -n "$NS" logs redis-sentinel-0 --tail=120 2>&1 | tr -d '\r' | grep -E 'failover|promot|selected|s_down|o_down|slave|replica|convert' | tail -30
