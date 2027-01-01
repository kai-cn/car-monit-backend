#!/usr/bin/env bash
# @description Redis Cluster 6 节点高可用验收：强杀一个主节点，验证副本自动升主、槽位完整、旧主回归副本、数据与在线登录恢复
# @author Tencent Hunyuan Hy
# @date 2027-01-02 03:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/138-redis-cluster-failover-test.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

pass=0; fail=0
chk() { local name="$1" cond="$2" detail="$3"; if [ "$cond" = "1" ]; then pass=$((pass+1)); echo "PASS $name | $detail"; else fail=$((fail+1)); echo "FAIL $name | $detail"; fi; }
ccli() { kubectl --context "$CTX" -n "$NS" exec "$1" -c redis -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli -c ${*:2}" 2>/dev/null | tr -d '\r'; }
try_login() {
  curl -s -m 5 -o /tmp/cf_cap.json http://127.0.0.1:19989/captchaImage 2>/dev/null
  local uuid raw code
  uuid=$(python3 -c "import json;print(json.load(open('/tmp/cf_cap.json')).get('uuid',''))" 2>/dev/null)
  [ -z "$uuid" ] && return 1
  raw=$(ccli redis-cluster-0 --raw GET "captcha_codes:$uuid")
  code=$(echo "$raw" | tr -d '"')
  [ -z "$code" ] && return 1
  curl -s -m 6 -o /tmp/cf_login.json -H 'Content-Type: application/json' -X POST http://127.0.0.1:19989/login \
    -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$code\",\"uuid\":\"$uuid\",\"rememberMe\":false}" >/dev/null 2>&1
  python3 -c "import json,sys;d=json.load(open('/tmp/cf_login.json'));sys.exit(0 if d.get('code')==200 and d.get('token') else 1)" 2>/dev/null
}

echo "===== 0. pre-state ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep redis-cluster
ccli redis-cluster-0 --raw CLUSTER INFO | grep -E 'cluster_state|cluster_slots_ok|cluster_known_nodes'
chk "pre login works" "$(try_login && echo 1 || echo 0)" "login"
PROBE="cm:verify:cluster:$(date +%s):{tag}"
ccli redis-cluster-0 SET "$PROBE" "cluster-probe" EX 3600 >/dev/null
TRAIL_BEFORE=$(for i in 0 1 2 3 4 5; do ccli redis-cluster-$i --raw DBSIZE; done | awk '{s+=$1} END{print s}')
echo "cluster_total_keys_before=$TRAIL_BEFORE"

# 找当前 master 节点（含 slot 分配）
pick=""
for i in 0 1 2 3 4 5; do
  if ccli redis-cluster-$i --raw ROLE | head -1 | grep -q '^master$'; then pick="redis-cluster-$i"; break; fi
done
echo "kill_master=$pick"
chk "found master pod" "$([ -n "$pick" ] && echo 1 || echo 0)" "pod=$pick"

echo
echo "===== 1. kill master $pick & wait replica promotion ====="
t0=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$pick" --force --grace-period=0 2>&1 | tail -1
failover_at=""; login_at=""
for t in $(seq 1 45); do
  now=$(( $(date +%s) - t0 ))
  # 从任意存活节点看 cluster_state 与 master 数
  st="fail"; masters=0; slotsok=0
  for i in 0 1 2 3 4 5; do
    p="redis-cluster-$i"
    [ "$p" = "$pick" ] && continue
    info=$(ccli "$p" --raw CLUSTER INFO)
    s=$(echo "$info" | grep '^cluster_state:' | cut -d: -f2)
    sl=$(echo "$info" | grep '^cluster_slots_ok:' | cut -d: -f2)
    if [ "$s" = "ok" ] && [ "${sl:-0}" = "16384" ]; then st="ok"; slotsok=16384; break; fi
  done
  masters=$(for i in 0 1 2 3 4 5; do ccli redis-cluster-$i --raw ROLE 2>/dev/null | head -1; done | grep -c '^master$')
  lo="no"; try_login && { lo="yes"; [ -z "$login_at" ] && login_at="$now"; }
  echo "[${now}s] cluster_state=$st slots_ok=$slotsok masters=$masters login=$lo"
  if [ "$st" = "ok" ] && [ -z "$failover_at" ]; then failover_at="$now"; fi
  if [ -n "$failover_at" ] && [ -n "$login_at" ] && [ "$masters" = "3" ]; then break; fi
  sleep 2
done
echo "failover_recovered_at=${failover_at:-never}s login_recovered_at=${login_at:-never}s"
chk "cluster recovered after master kill" "$([ -n "$failover_at" ] && echo 1 || echo 0)" "recovered_at=${failover_at:-never}s"
chk "login recovered after failover" "$([ -n "$login_at" ] && echo 1 || echo 0)" "login_at=${login_at:-never}s"

echo
echo "===== 2. old master pod rejoin & data intact ====="
for t in $(seq 1 45); do
  phase=$(kubectl --context "$CTX" -n "$NS" get pod "$pick" -o jsonpath='{.status.phase}' 2>/dev/null)
  role=$(ccli "$pick" --raw ROLE | head -1)
  echo "[$t] $pick phase=$phase role=$role"
  if [ "$phase" = "Running" ] && [ "$role" = "slave" ]; then break; fi
  sleep 2
done
chk "old master rejoined as replica" "$([ "$role" = "slave" ] && echo 1 || echo 0)" "phase=$phase role=$role"
v=$(ccli redis-cluster-1 --raw GET "$PROBE")
chk "probe key intact after failover" "$([ "$v" = "cluster-probe" ] && echo 1 || echo 0)" "value=$v"
TRAIL_AFTER=$(for i in 0 1 2 3 4 5; do ccli redis-cluster-$i --raw DBSIZE; done | awk '{s+=$1} END{print s}')
chk "cluster keys preserved" "$([ "${TRAIL_AFTER:-0}" -ge "$((TRAIL_BEFORE-10))" ] && echo 1 || echo 0)" "before=$TRAIL_BEFORE after=$TRAIL_AFTER"

echo
echo "===== 3. final topology ====="
sleep 5
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-cluster|car-monit-backend|car-monit-api'
for i in 0 1 2 3 4 5; do
  echo "redis-cluster-$i role=$(ccli redis-cluster-$i --raw ROLE | head -1) state=$(ccli redis-cluster-$i --raw CLUSTER INFO | grep '^cluster_state:' | cut -d: -f2)"
done
echo "masters=$(for i in 0 1 2 3 4 5; do ccli redis-cluster-$i --raw ROLE | head -1; done | grep -c '^master$')"
echo
echo "===== SUMMARY pass=$pass fail=$fail ====="
