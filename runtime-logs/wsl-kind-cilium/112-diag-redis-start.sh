#!/usr/bin/env bash
# @description 诊断故障切换后 redis-ha-0 重启耗时与 link=down：查看 pod state、当前/上一次容器日志、复制状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/112-diag-redis-start.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. pods & final roles ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
for p in redis-ha-0 redis-ha-1; do
  echo "--- $p"
  echo "role=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r')"
  kubectl --context "$CTX" -n "$NS" exec "$p" -- redis-cli INFO replication 2>/dev/null | tr -d '\r' | grep -E '^(role|master_host|master_port|master_link_status|master_link_down_since_seconds|slave_repl_offset|master_sync_in_progress):'
done

echo
echo "===== 2. sentinel view ====="
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL get-master-addr-by-name car-monit-master 2>&1 | tr -d '\r' | paste -sd' '
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL replicas car-monit-master 2>&1 | tr -d '\r' | grep -E '^(ip|port|master-link-status|flags)$' | paste - - - - | head -4
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL ckquorum car-monit-master 2>&1 | tr -d '\r'

echo
echo "===== 3. redis-ha-0 current container log ====="
kubectl --context "$CTX" -n "$NS" logs redis-ha-0 -c redis --tail=15 2>&1 | tr -d '\r' | tail -12

echo
echo "===== 4. redis-ha-0 previous container log (if restarted) ====="
kubectl --context "$CTX" -n "$NS" logs redis-ha-0 -c redis --previous --tail=40 2>&1 | tr -d '\r' | tail -30 || true

echo
echo "===== 5. init container log / pod describe events ====="
kubectl --context "$CTX" -n "$NS" describe pod redis-ha-0 2>&1 | sed -n '/Events:/,$p' | tail -12
