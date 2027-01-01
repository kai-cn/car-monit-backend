#!/usr/bin/env bash
# @description Redis Sentinel 高可用最终验收（动态识别主 Pod）：强制杀主 → 自动切主 → 旧主回归副本 → 数据完整；再切回验证持久化
# @author Tencent Hunyuan Hy
# @date 2027-01-02 00:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/123-redis-ha-failover-final.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

pass=0; fail=0
chk() { local name="$1" cond="$2" detail="$3"; if [ "$cond" = "1" ]; then pass=$((pass+1)); echo "PASS $name | $detail"; else fail=$((fail+1)); echo "FAIL $name | $detail"; fi; }
rcli() { kubectl --context "$CTX" -n "$NS" exec "$1" -c redis -- redis-cli "${@:2}" 2>/dev/null | tr -d '\r'; }
scli() { kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 "$@" 2>/dev/null | tr -d '\r'; }
pod_by_ip() { kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers 2>/dev/null | awk -v ip="$1" '$6==ip {print $1}'; }
master_ip() { scli SENTINEL get-master-addr-by-name car-monit-master | head -1; }

echo "===== 0. initial topology ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
MIP=$(master_ip); MPOD=$(pod_by_ip "$MIP")
echo "master_ip=$MIP master_pod=$MPOD"
chk "sentinel has current master" "$([ -n "$MPOD" ] && echo 1 || echo 0)" "ip=$MIP pod=$MPOD"
OTHER=$([ "$MPOD" = "redis-ha-0" ] && echo redis-ha-1 || echo redis-ha-0)
echo "other=$OTHER role=$(rcli "$OTHER" ROLE | head -1) link=$(rcli "$OTHER" INFO replication | grep '^master_link_status:' | cut -d: -f2)"

echo
echo "===== 1. probe write + baseline ====="
PROBE="cm:verify:ha:$(date +%s)"
rcli "$MPOD" SET "$PROBE" "ha-probe-value" EX 3600 >/dev/null
chk "write probe to master($MPOD)" "$([ "$(rcli "$MPOD" GET "$PROBE")" = "ha-probe-value" ] && echo 1 || echo 0)" "key=$PROBE"
TRAIL_BEFORE=$(kubectl --context "$CTX" -n "$NS" exec "$MPOD" -c redis -- sh -c "redis-cli --scan --pattern 'trail:live:*' | wc -l" 2>/dev/null | tr -d '\r')
echo "trail_live_keys=$TRAIL_BEFORE"

echo
echo "===== 2. kill master pod $MPOD ====="
t0=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$MPOD" --force --grace-period=0 2>&1 | tail -1
NEWMIP=""; NEWPOD=""
for i in $(seq 1 45); do
  ip=$(master_ip)
  if [ -n "$ip" ] && [ "$ip" != "$MIP" ]; then
    p=$(pod_by_ip "$ip")
    r=""
    [ -n "$p" ] && r=$(rcli "$p" ROLE | head -1)
    echo "[$i] new_master_ip=$ip pod=$p role=$r"
    if [ "$r" = "master" ]; then NEWMIP="$ip"; NEWPOD="$p"; break; fi
  else
    echo "[$i] sentinel_master_ip=$ip (unchanged)"
  fi
  sleep 2
done
t1=$(date +%s)
echo "failover_seconds=$((t1-t0)) new_master=$NEWPOD"
chk "sentinel promoted replica" "$([ -n "$NEWPOD" ] && [ "$NEWPOD" = "$OTHER" ] && echo 1 || echo 0)" "old=$MPOD new=${NEWPOD:-none} elapsed=$((t1-t0))s"

echo
echo "===== 3. old master pod rejoins as replica ====="
for i in $(seq 1 45); do
  phase=$(kubectl --context "$CTX" -n "$NS" get pod "$MPOD" -o jsonpath='{.status.phase}' 2>/dev/null)
  role=$(rcli "$MPOD" ROLE | head -1)
  link=$(rcli "$MPOD" INFO replication | grep '^master_link_status:' | cut -d: -f2)
  echo "[$i] $MPOD phase=$phase role=$role link=$link"
  if [ "$role" = "slave" ] && [ "$link" = "up" ]; then break; fi
  sleep 2
done
chk "old master rejoined as replica" "$([ "$role" = "slave" ] && [ "$link" = "up" ] && echo 1 || echo 0)" "role=$role link=$link"

echo
echo "===== 4. data intact ====="
v1=$(rcli "$NEWPOD" GET "$PROBE")
v2=$(rcli "$MPOD" GET "$PROBE")
chk "probe key on new master" "$([ "$v1" = "ha-probe-value" ] && echo 1 || echo 0)" "value=$v1"
chk "probe key on rejoined replica" "$([ "$v2" = "ha-probe-value" ] && echo 1 || echo 0)" "value=$v2"
TRAIL_AFTER=$(kubectl --context "$CTX" -n "$NS" exec "$NEWPOD" -c redis -- sh -c "redis-cli --scan --pattern 'trail:live:*' | wc -l" 2>/dev/null | tr -d '\r')
chk "trail live keys intact" "$([ "${TRAIL_AFTER:-0}" -ge "$((TRAIL_BEFORE-5))" ] && echo 1 || echo 0)" "before=$TRAIL_BEFORE after=$TRAIL_AFTER"

echo
echo "===== 5. persistence & failback: mark key then kill new master $NEWPOD ====="
MARK="cm:verify:aof:$(date +%s)"
rcli "$NEWPOD" SET "$MARK" "persisted" EX 7200 >/dev/null
echo "aof=$(rcli "$NEWPOD" INFO persistence | grep '^aof_enabled:' | cut -d: -f2) rdb_last=$(rcli "$NEWPOD" INFO persistence | grep '^rdb_last_bgsave_status:' | cut -d: -f2)"
sleep 1
t2=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$NEWPOD" --force --grace-period=0 2>&1 | tail -1
BACKMIP=""; BACKPOD=""
for i in $(seq 1 60); do
  ip=$(master_ip)
  if [ -n "$ip" ] && [ "$ip" != "$NEWMIP" ]; then
    p=$(pod_by_ip "$ip")
    r=""
    [ -n "$p" ] && r=$(rcli "$p" ROLE | head -1)
    echo "[$i] sentinel_master_ip=$ip pod=$p role=$r"
    if [ "$r" = "master" ]; then BACKMIP="$ip"; BACKPOD="$p"; break; fi
  else
    echo "[$i] sentinel_master_ip=$ip (unchanged)"
  fi
  sleep 2
done
t3=$(date +%s)
echo "failback_seconds=$((t3-t2)) back_master=${BACKPOD:-none}"
chk "failback promoted original pod" "$([ -n "$BACKPOD" ] && echo 1 || echo 0)" "master=${BACKPOD:-none} elapsed=$((t3-t2))s"
vm=""; vp=""
[ -n "$BACKPOD" ] && vm=$(rcli "$BACKPOD" GET "$MARK") && vp=$(rcli "$BACKPOD" GET "$PROBE")
chk "data persisted across failback" "$([ "$vm" = "persisted" ] && [ "$vp" = "ha-probe-value" ] && echo 1 || echo 0)" "mark=$vm probe=$vp"

echo
echo "===== 6. final topology ====="
sleep 6
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel'
scli SENTINEL ckquorum car-monit-master
echo "sentinel_replicas:"; scli SENTINEL replicas car-monit-master | paste -sd' ' | sed 's/name/\nname/g' | cut -c1-180
echo "===== SUMMARY pass=$pass fail=$fail ====="
