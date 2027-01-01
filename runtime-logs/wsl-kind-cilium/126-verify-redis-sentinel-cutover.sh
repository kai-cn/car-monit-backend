#!/usr/bin/env bash
# @description 切换后核查：Sentinel 视图、Redis 主从/客户端来源、flink-job 实时副本连接、flink-cdc 错误行定位
# @author Tencent Hunyuan Hy
# @date 2027-01-02 01:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/126-verify-redis-sentinel-cutover.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
S="kubectl --context $CTX -n $NS exec redis-sentinel-0 -- redis-cli -p 26379"

echo "===== 1. pods (ip/role) ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -vE 'Completed|pg-ha' | awk '{print $1, $3, $6, $7}'

echo "===== 2. sentinel view ====="
$S SENTINEL get-master-addr-by-name car-monit-master 2>&1 | tr -d '\r' | paste -sd' '
$S SENTINEL ckquorum car-monit-master 2>&1 | tr -d '\r'
$S SENTINEL master car-monit-master 2>/dev/null | tr -d '\r' | paste - - | grep -E '^(ip|num-slaves|num-other-sentinels|flags)' || true
echo "--- known replicas ---"
$S SENTINEL replicas car-monit-master 2>/dev/null | tr -d '\r' | paste -sd' ' | sed 's/name/\nname/g' | cut -c1-150

echo "===== 3. redis-ha roles & clients ====="
MIP=$($S SENTINEL get-master-addr-by-name car-monit-master 2>/dev/null | head -1 | tr -d '\r')
MPOD=$(kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers | awk -v ip="$MIP" '$6==ip {print $1}')
echo "master_pod=$MPOD ip=$MIP"
for p in redis-ha-0 redis-ha-1; do
  echo "$p ip=$(kubectl --context "$CTX" -n "$NS" get pod "$p" -o jsonpath='{.status.podIP}') role=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r') link=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- redis-cli INFO replication 2>/dev/null | grep '^master_link_status:' | cut -d: -f2 | tr -d '\r')"
done
echo "--- client source IPs on master ---"
kubectl --context "$CTX" -n "$NS" exec "$MPOD" -- redis-cli CLIENT LIST 2>/dev/null | tr -d '\r' | awk '{print $2}' | sort | uniq -c | head -20

echo "===== 4. flink-job logs (redis/sink) ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-job --tail=200 2>&1 | grep -aiE 'redis|masterreplica|sentinel|ERROR|Exception' | tail -10

echo "===== 5. flink-cdc latest error lines ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-cdc --tail=500 2>&1 | grep -aE 'ERROR|Exception' | tail -6
