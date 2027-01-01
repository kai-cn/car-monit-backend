#!/usr/bin/env bash
# @description Redis Sentinel 高可用验收：主从复制、强制杀主自动切换（往返两次）、数据持久化（AOF）与副本重建
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/109-redis-ha-failover-test.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

pass=0; fail=0
chk() { local name="$1" cond="$2" detail="$3"; if [ "$cond" = "1" ]; then pass=$((pass+1)); echo "PASS $name | $detail"; else fail=$((fail+1)); echo "FAIL $name | $detail"; fi; }
rcli() { kubectl --context "$CTX" -n "$NS" exec "$1" -- redis-cli "${@:2}" 2>/dev/null | tr -d '\r'; }
scli() { kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 "$@" 2>/dev/null | tr -d '\r'; }

echo "===== 0. deploy updated redis-start configmap & ensure pods running ====="
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s
kubectl --context "$CTX" apply -f "$BASE/21a-redis-ha.yaml" 2>&1 | head -3
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'

echo
echo "===== 1. pre-failover topology ====="
MASTER_IP=$(scli SENTINEL get-master-addr-by-name car-monit-master | head -1)
echo "sentinel_master_ip=$MASTER_IP"
for p in redis-ha-0 redis-ha-1; do
  echo "$p ip=$(kubectl --context "$CTX" -n "$NS" get pod "$p" -o jsonpath='{.status.podIP}') role=$(rcli "$p" ROLE | head -1) link=$(rcli "$p" INFO replication | grep '^master_link_status:' | cut -d: -f2)"
done
PROBE_KEY="cm:verify:ha:$(date +%s)"
PROBE_VAL="ha-probe-value"
rcli redis-ha-0 SET "$PROBE_KEY" "$PROBE_VAL" EX 3600 >/dev/null
chk "write probe to master" "$([ "$(rcli redis-ha-0 GET "$PROBE_KEY")" = "$PROBE_VAL" ] && echo 1 || echo 0)" "key=$PROBE_KEY"
TRAIL_BEFORE=$(kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- sh -c "redis-cli --scan --pattern 'trail:live:*' | wc -l" 2>/dev/null | tr -d '\r')
echo "trail_live_keys_before=$TRAIL_BEFORE"

echo
echo "===== 2. kill current master pod (force) & wait sentinel failover ====="
OLD=$(kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers | awk -v ip="$MASTER_IP" '$6==ip {print $1}')
echo "old_master_pod=$OLD"
t0=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$OLD" --force --grace-period=0 2>&1
NEW=""
for i in $(seq 1 60); do
  mip=$(scli SENTINEL get-master-addr-by-name car-monit-master | head -1)
  if [ -n "$mip" ] && [ "$mip" != "$MASTER_IP" ]; then
    # 确认新主可用且角色 master
    pod=$(kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers | awk -v ip="$mip" '$6==ip {print $1}')
    role=""
    [ -n "$pod" ] && role=$(rcli "$pod" ROLE | head -1)
    echo "[$i] new_master_ip=$mip pod=$pod role=$role"
    if [ "$role" = "master" ]; then NEW="$pod"; break; fi
  else
    echo "[$i] sentinel still points to $mip"
  fi
  sleep 2
done
t1=$(date +%s)
echo "failover_promoted_in=$((t1-t0))s new_master=${NEW:-none}"
chk "sentinel promoted replica after master kill" "$([ -n "$NEW" ] && [ "$NEW" != "$OLD" ] && echo 1 || echo 0)" "old=$OLD new=${NEW:-none} elapsed=$((t1-t0))s"

echo
echo "===== 3. wait old master pod restart & rejoin as replica ====="
for i in $(seq 1 45); do
  phase=$(kubectl --context "$CTX" -n "$NS" get pod "$OLD" -o jsonpath='{.status.phase}' 2>/dev/null)
  role=$(rcli "$OLD" ROLE 2>/dev/null | head -1)
  link=$(rcli "$OLD" INFO replication 2>/dev/null | grep '^master_link_status:' | cut -d: -f2)
  echo "[$i] $OLD phase=$phase role=$role link=$link"
  if [ "$phase" = "Running" ] && [ "$role" = "slave" ] && [ "$link" = "up" ]; then break; fi
  sleep 2
done
chk "$OLD rejoined as replica of new master" "$([ "$role" = "slave" ] && [ "$link" = "up" ] && echo 1 || echo 0)" "role=$role link=$link"

echo
echo "===== 4. data intact on new master & old rejoined replica ====="
NM_ROLE=$(rcli "$NEW" ROLE | head -1)
v_new=$(rcli "$NEW" GET "$PROBE_KEY")
v_old=$(rcli "$OLD" GET "$PROBE_KEY")
chk "new master serves probe key" "$([ "$NM_ROLE" = "master" ] && [ "$v_new" = "$PROBE_VAL" ] && echo 1 || echo 0)" "role=$NM_ROLE probe=$v_new"
chk "old master (now replica) has probe key" "$([ "$v_old" = "$PROBE_VAL" ] && echo 1 || echo 0)" "probe=$v_old"
TRAIL_AFTER=$(kubectl --context "$CTX" -n "$NS" exec "$NEW" -- sh -c "redis-cli --scan --pattern 'trail:live:*' | wc -l" 2>/dev/null | tr -d '\r')
chk "live trail keys intact after failover" "$([ "${TRAIL_AFTER:-0}" -ge "$((TRAIL_BEFORE-5))" ] && echo 1 || echo 0)" "before=$TRAIL_BEFORE after=$TRAIL_AFTER"
echo "sentinel replicas now:"; scli SENTINEL replicas car-monit-master | grep -E '^(name|ip|port|master-link-status)$' | paste - - - - - | head -4

echo
echo "===== 5. persistence marker via AOF/RDB & failback test (kill new master) ====="
MARK_KEY="cm:verify:aof:$(date +%s)"
rcli "$NEW" SET "$MARK_KEY" "persisted" EX 7200 >/dev/null
echo "aof=$(rcli "$NEW" INFO persistence | grep -E '^aof_enabled:' | cut -d: -f2) appendfsync=everysec rdb_last=$(rcli "$NEW" INFO persistence | grep '^rdb_last_bgsave_status:' | cut -d: -f2)"
t2=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$NEW" --force --grace-period=0 2>&1
BACK=""
for i in $(seq 1 60); do
  pod0_role=$(rcli "$OLD" ROLE 2>/dev/null | head -1)
  mip=$(scli SENTINEL get-master-addr-by-name car-monit-master | head -1)
  echo "[$i] $OLD role=$pod0_role sentinel_master_ip=$mip"
  if [ "$pod0_role" = "master" ]; then BACK="$OLD"; break; fi
  sleep 2
done
t3=$(date +%s)
echo "failback_promoted_in=$((t3-t2))s master_back=${BACK:-none}"
chk "failback to original pod" "$([ -n "$BACK" ] && echo 1 || echo 0)" "master=${BACK:-none} elapsed=$((t3-t2))s"
v_back=$(rcli "$BACK" GET "$MARK_KEY")
v_probe=$(rcli "$BACK" GET "$PROBE_KEY")
chk "data persisted across failback" "$([ "$v_back" = "persisted" ] && [ "$v_probe" = "$PROBE_VAL" ] && echo 1 || echo 0)" "mark=$v_back probe=$v_probe"

echo
echo "===== 6. final topology ====="
sleep 8
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
scli SENTINEL ckquorum car-monit-master
for p in redis-ha-0 redis-ha-1; do
  echo "$p role=$(rcli "$p" ROLE | head -1) link=$(rcli "$p" INFO replication | grep '^master_link_status:' | cut -d: -f2) dbsize=$(rcli "$p" DBSIZE)"
done
echo
echo "===== SUMMARY pass=$pass fail=$fail ====="
