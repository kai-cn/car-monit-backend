#!/usr/bin/env bash
# @description Redis Cluster 切换验收（CLUSTER FAILOVER 优雅切换）：副本升主、原主降从、槽位与数据完整、在线登录恢复；并验证备份 CronJob
# @author Tencent Hunyuan Hy
# @date 2027-01-02 04:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/139-redis-cluster-switchover-test.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

pass=0; fail=0
chk() { local name="$1" cond="$2" detail="$3"; if [ "$cond" = "1" ]; then pass=$((pass+1)); echo "PASS $name | $detail"; else fail=$((fail+1)); echo "FAIL $name | $detail"; fi; }
ccli() { local p="$1"; shift; kubectl --context "$CTX" -n "$NS" exec "$p" -c redis -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli -c $*" 2>/dev/null | tr -d '\r'; }
try_login() {
  curl -s -m 5 -o /tmp/sf_cap.json http://127.0.0.1:19989/captchaImage 2>/dev/null
  local uuid raw code
  uuid=$(python3 -c "import json;print(json.load(open('/tmp/sf_cap.json')).get('uuid',''))" 2>/dev/null)
  [ -z "$uuid" ] && return 1
  raw=$(ccli redis-cluster-0 --raw GET "captcha_codes:$uuid")
  code=$(echo "$raw" | tr -d '"')
  [ -z "$code" ] && return 1
  curl -s -m 6 -o /tmp/sf_login.json -H 'Content-Type: application/json' -X POST http://127.0.0.1:19989/login \
    -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$code\",\"uuid\":\"$uuid\",\"rememberMe\":false}" >/dev/null 2>&1
  python3 -c "import json,sys;d=json.load(open('/tmp/sf_login.json'));sys.exit(0 if d.get('code')==200 and d.get('token') else 1)" 2>/dev/null
}

echo "===== 0. locate a master and its replica ====="
# 选一个 slave 节点执行 CLUSTER FAILOVER，让它取代其所属 master
SLAVE_POD=""
for i in 0 1 2 3 4 5; do
  p="redis-cluster-$i"
  role=$(kubectl --context "$CTX" -n "$NS" exec "$p" -c redis -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw ROLE' 2>/dev/null | head -1 | tr -d '\r')
  if [ "$role" = "slave" ]; then SLAVE_POD="$p"; break; fi
done
echo "failover_target_replica=$SLAVE_POD"
chk "found replica for failover" "$([ -n "$SLAVE_POD" ] && echo 1 || echo 0)" "pod=$SLAVE_POD"
PROBE="cm:verify:failover:$(date +%s):{tag}"
ccli redis-cluster-0 SET "$PROBE" "switchover-probe" EX 3600 >/dev/null
chk "pre login works" "$(try_login && echo 1 || echo 0)" "login"
BEFORE_MASTERS=$(for i in 0 1 2 3 4 5; do kubectl --context "$CTX" -n "$NS" exec redis-cluster-$i -c redis -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw ROLE' 2>/dev/null | head -1; done | tr -d '\r' | grep -c '^master$')
echo "masters_before=$BEFORE_MASTERS"

echo
echo "===== 1. CLUSTER FAILOVER on replica $SLAVE_POD ====="
t0=$(date +%s)
out=$(kubectl --context "$CTX" -n "$NS" exec "$SLAVE_POD" -c redis -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER FAILOVER' 2>&1 | tr -d '\r')
echo "failover_cmd=$out"
NEW_SLAVE_ROLE=""
for t in $(seq 1 30); do
  now=$(( $(date +%s) - t0 ))
  role=$(kubectl --context "$CTX" -n "$NS" exec "$SLAVE_POD" -c redis -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw ROLE' 2>/dev/null | head -1 | tr -d '\r')
  echo "[${now}s] $SLAVE_POD role=$role"
  if [ "$role" = "master" ]; then NEW_SLAVE_ROLE="master"; break; fi
  sleep 2
done
t1=$(date +%s)
chk "replica promoted to master" "$([ "$NEW_SLAVE_ROLE" = "master" ] && echo 1 || echo 0)" "pod=$SLAVE_POD elapsed=$((t1-t0))s"

echo
echo "===== 2. wait cluster consistent: 3 masters / 3 slaves, slots 16384 ok ====="
for t in $(seq 1 30); do
  okcnt=0; masters=0
  for i in 0 1 2 3 4 5; do
    p="redis-cluster-$i"
    info=$(kubectl --context "$CTX" -n "$NS" exec "$p" -c redis -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw CLUSTER INFO' 2>/dev/null | tr -d '\r')
    s=$(echo "$info" | grep '^cluster_state:' | cut -d: -f2)
    sl=$(echo "$info" | grep '^cluster_slots_ok:' | cut -d: -f2)
    r=$(kubectl --context "$CTX" -n "$NS" exec "$p" -c redis -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw ROLE' 2>/dev/null | head -1 | tr -d '\r')
    [ "$r" = "master" ] && masters=$((masters+1))
    [ "$s" = "ok" ] && [ "$sl" = "16384" ] && okcnt=$((okcnt+1))
  done
  echo "[$t] nodes_healthy=$okcnt/6 masters=$masters"
  if [ "$okcnt" = "6" ] && [ "$masters" = "3" ]; then break; fi
  sleep 2
done
chk "cluster consistent after switchover" "$([ "$okcnt" = "6" ] && [ "$masters" = "3" ] && echo 1 || echo 0)" "healthy=$okcnt/6 masters=$masters"

echo
echo "===== 3. data & apps ====="
v=$(ccli redis-cluster-0 --raw GET "$PROBE")
chk "probe data intact after switchover" "$([ "$v" = "switchover-probe" ] && echo 1 || echo 0)" "value=$v"
login_at=""
t2=$(date +%s)
for t in $(seq 1 30); do
  now=$(( $(date +%s) - t2 ))
  if try_login; then login_at="$now"; echo "[+${now}s] login=ok"; break; fi
  echo "[+${now}s] login=fail"
  sleep 2
done
chk "app login recovered after switchover" "$([ -n "$login_at" ] && echo 1 || echo 0)" "login_recovered_after=${login_at:-never}s"

echo
echo "===== 4. backup CronJob manual run ====="
kubectl --context "$CTX" apply -f "$BASE/k8s/22-redis-backup.yaml" >/dev/null 2>&1
kubectl --context "$CTX" -n "$NS" delete job car-monit-redis-backup-test --ignore-not-found >/dev/null 2>&1 || true
kubectl --context "$CTX" -n "$NS" create job --from=cronjob/car-monit-redis-backup car-monit-redis-backup-test >/dev/null 2>&1
kubectl --context "$CTX" -n "$NS" wait --for=condition=complete job/car-monit-redis-backup-test --timeout=180s >/dev/null 2>&1 || true
jstatus=$(kubectl --context "$CTX" -n "$NS" get job car-monit-redis-backup-test -o jsonpath='{.status.succeeded}' 2>/dev/null)
echo "backup_job_succeeded=$jstatus"
kubectl --context "$CTX" -n "$NS" logs job/car-monit-redis-backup-test --tail=30 2>&1 | tr -d '\r'
chk "backup cronjob succeeded" "$([ "$jstatus" = "1" ] && echo 1 || echo 0)" "succeeded=$jstatus"
kubectl --context "$CTX" -n "$NS" delete job car-monit-redis-backup-test --ignore-not-found >/dev/null 2>&1 || true

echo
echo "===== 5. final topology ====="
for i in 0 1 2 3 4 5; do
  echo "redis-cluster-$i role=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-$i -c redis -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --raw ROLE' 2>/dev/null | head -1 | tr -d '\r')"
done
echo "===== SUMMARY pass=$pass fail=$fail ====="
