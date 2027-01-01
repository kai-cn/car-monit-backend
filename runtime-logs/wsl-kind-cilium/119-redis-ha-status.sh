#!/usr/bin/env bash
# @description 快速查看 Redis HA 当前状态（pods、角色、sentinel 视图），用于等待后台重建脚本完成
# @author Tencent Hunyuan Hy
# @date 2027-01-02 00:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/119-redis-ha-status.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
echo "===== pods ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
echo "===== sentinel view ====="
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL get-master-addr-by-name car-monit-master 2>&1 | tr -d '\r' | paste -sd' '
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL ckquorum car-monit-master 2>&1 | tr -d '\r'
echo "slaves=$(kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL master car-monit-master 2>/dev/null | tr -d '\r' | paste - - | grep -E '^num-slaves' || true)"
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL replicas car-monit-master 2>&1 | tr -d '\r' | paste -sd' ' | sed 's/name/\nname/g' | cut -c1-200
for p in redis-ha-0 redis-ha-1; do
  echo "$p role=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r') link=$(kubectl --context "$CTX" -n "$NS" exec "$p" -- redis-cli INFO replication 2>/dev/null | grep '^master_link_status:' | cut -d: -f2 | tr -d '\r')"
done
echo "===== r0/r1 logs ====="
kubectl --context "$CTX" -n "$NS" logs redis-ha-0 -c redis --tail=3 2>&1 | tr -d '\r' | head -3
kubectl --context "$CTX" -n "$NS" logs redis-ha-1 -c redis --tail=3 2>&1 | tr -d '\r' | head -3
