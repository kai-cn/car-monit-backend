#!/usr/bin/env bash
# @description CNPG 高可用故障切换验证：强杀主实例 Pod → 自动选举新主 / -rw 切换 / 旧主重建为副本 / 数据完整 / 应用可恢复访问
# @author Tencent Hunyuan Hy
# @date 2027-01-01 16:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/85-failover-test.sh
# @dependencies 集群健康（-1 为主）；端口转发 18080/19902/19989 正常
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha
ENV_FILE=/srv/env/wsl-prod.env

INT_TOKEN=$(grep -E '^TRAFFIC_INTERNAL_TOKEN=' "$ENV_FILE" | head -1 | cut -d= -f2-)
REDIS_CLI="kubectl --context $CTX -n $NS exec deploy/car-monit-redis -- redis-cli"

pass=0; fail=0
chk() { local name="$1" cond="$2" detail="$3"; if [ "$cond" = "1" ]; then pass=$((pass+1)); echo "PASS $name | $detail"; else fail=$((fail+1)); echo "FAIL $name | $detail"; fi; }
json() { python3 -c "import json,sys;d=json.load(open('$1'));print(eval(sys.argv[1]))" "$2" 2>/dev/null; }

echo "===== 1. before failover ====="
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o wide 2>&1
POLD=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
echo "primary_before=$POLD"
TRAIL_BEFORE=$(kubectl --context "$CTX" -n "$NS" exec "$POLD" -c postgres -- psql -U postgres -d traffic -At -c "select count(*) from jl_data01.zdata_trail_fitting;" 2>/dev/null | tr -d '\r')
echo "trail_count_before=$TRAIL_BEFORE"

echo
echo "===== 2. kill primary pod $POLD (grace=0, simulate crash) ====="
t0=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$POLD" --force --grace-period=0 2>&1

PNEW=""
for i in $(seq 1 36); do
  prim=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
  phase=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.phase}' 2>/dev/null)
  ready=$(kubectl --context "$CTX" -n "$NS" get pods -l "cnpg.io/cluster=$CL" --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "[$i] primary=$prim phase=$phase ready=$ready"
  if [ -n "$prim" ] && [ "$prim" != "$POLD" ] && [ "$phase" = "Cluster in healthy state" ] && [ "$ready" = "2" ]; then
    PNEW="$prim"
    break
  fi
  sleep 5
done
t1=$(date +%s)
echo "failover_detected_seconds=$((t1-t0)) new_primary=${PNEW:-<none>}"
chk "new primary elected" "$([ -n "$PNEW" ] && [ "$PNEW" != "$POLD" ] && echo 1 || echo 0)" "old=$POLD new=${PNEW:-none} elapsed=$((t1-t0))s"

echo
echo "===== 3. after failover state ====="
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pods -l "cnpg.io/cluster=$CL" -o wide 2>&1
for s in "$CL-rw" "$CL-ro"; do
  echo -n "$s -> "
  kubectl --context "$CTX" -n "$NS" get endpoints "$s" -o jsonpath='{range .subsets[*]}{range .addresses[*]}{.ip}:{.targetRef.name}{" "}{end}{end}{"\n"}' 2>&1
done

echo
echo "===== 4. new primary replication & data ====="
PRIM_NOW=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
kubectl --context "$CTX" -n "$NS" exec "$PRIM_NOW" -c postgres -- psql -U postgres -d traffic -At -c "
select 'replica='||application_name||' state='||state||' sync='||sync_state||' sent='||sent_lsn||' replay='||replay_lsn from pg_stat_replication;
select 'sync_standby_names='||current_setting('synchronous_standby_names')||' synchronous_commit='||current_setting('synchronous_commit');
select 'trail_count='||count(*) from jl_data01.zdata_trail_fitting;" 2>&1

TRAIL_AFTER=$(kubectl --context "$CTX" -n "$NS" exec "$PRIM_NOW" -c postgres -- psql -U postgres -d traffic -At -c "select count(*) from jl_data01.zdata_trail_fitting;" 2>/dev/null | tr -d '\r')
chk "data intact after failover" "$([ "$TRAIL_AFTER" = "$TRAIL_BEFORE" ] && echo 1 || echo 0)" "before=$TRAIL_BEFORE after=$TRAIL_AFTER"

# write probe via rw service with app user
APPUSER=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.username}' | base64 -d)
APPPASS=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.password}' | base64 -d)
APPDB=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-app" -o jsonpath='{.data.dbname}' | base64 -d)
w_out=$(kubectl --context "$CTX" -n "$NS" exec "$PRIM_NOW" -c postgres -- env PGPASSWORD="$APPPASS" psql -h "$CL-rw" -U "$APPUSER" -d "$APPDB" -At -c "create table if not exists public.ha_failover_probe(id serial primary key, note text); insert into public.ha_failover_probe(note) values ('after-failover'); select 'write_ok='||count(*) from public.ha_failover_probe;" 2>&1 | tr -d '\r')
echo "$w_out"
chk "write via rw service after failover" "$(echo "$w_out" | grep -q 'write_ok=' && echo 1 || echo 0)" "$(echo "$w_out" | tail -1)"

echo
echo "===== 5. app recovery checks (with retries) ====="
sleep 6
# backend login + query
login_ok=0; be_fit=""; be_total=""
for attempt in 1 2 3 4 5 6; do
  curl -s -m 10 -o /tmp/fo_cap.json "http://127.0.0.1:19989/captchaImage"
  CAP_UUID=$(json /tmp/fo_cap.json 'd.get("uuid")')
  CAP_CODE=$($REDIS_CLI get "captcha_codes:$CAP_UUID" 2>/dev/null | tr -d '"')
  st=$(curl -s -m 10 -o /tmp/fo_login.json -w '%{http_code}' -H 'Content-Type: application/json' -X POST "http://127.0.0.1:19989/login" -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CAP_CODE\",\"uuid\":\"$CAP_UUID\",\"rememberMe\":false}")
  TOKEN=$(json /tmp/fo_login.json 'd.get("token")')
  if [ -n "$TOKEN" ]; then login_ok=1; break; fi
  echo "login attempt $attempt not ready (http=$st), wait 5s"
  sleep 5
done
chk "backend login after failover" "$login_ok" "attempts=$attempt"
if [ -n "${TOKEN:-}" ]; then
  for attempt in 1 2 3 4 5 6; do
    st=$(curl -s -m 20 -H "Authorization: Bearer $TOKEN" -o /tmp/fo_fit.json -w '%{http_code}' "http://127.0.0.1:19989/base/fitting/list?pageNum=1&pageSize=10")
    be_fit=$(json /tmp/fo_fit.json 'd.get("code")')
    be_total=$(json /tmp/fo_fit.json 'd.get("total")')
    [ "$st" = "200" ] && [ "$be_fit" = "200" ] && break
    echo "query attempt $attempt not ready (http=$st code=$be_fit), wait 5s"
    sleep 5
  done
  chk "backend fitting list after failover" "$([ "$st" = "200" ] && [ "$be_fit" = "200" ] && echo 1 || echo 0)" "http=$st code=$be_fit total=$be_total"
fi
# api internal
st=$(curl -s -m 20 -H "X-Internal-Token: $INT_TOKEN" -o /tmp/fo_api.json -w '%{http_code}' "http://127.0.0.1:19902/api/v1/internal/base/fitting/list?pageNum=1&pageSize=10")
chk "api internal fitting after failover" "$([ "$st" = "200" ] && [ "$(json /tmp/fo_api.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/fo_api.json 'd.get("code")') total=$(json /tmp/fo_api.json 'd.get("total")')"
# front
st=$(curl -s -m 10 -o /tmp/fo_front.html -w '%{http_code}' "http://127.0.0.1:18080/")
chk "front / after failover" "$([ "$st" = "200" ] && echo 1 || echo 0)" "http=$st"

echo
echo "===== 6. app connections after failover ====="
kubectl --context "$CTX" -n "$NS" exec "$PRIM_NOW" -c postgres -- psql -U postgres -d traffic -At -c "
select coalesce(application_name,'-')||'|'||coalesce(client_addr::text,'local')||'|'||state||'|'||cnt from (select application_name, client_addr, state, count(*) cnt from pg_stat_activity where datname='traffic' group by 1,2,3) t order by 1;" 2>&1

echo
echo "===== SUMMARY pass=$pass fail=$fail new_primary=${PNEW:-none} failover_seconds=$((t1-t0)) ====="
