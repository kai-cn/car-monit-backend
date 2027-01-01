#!/usr/bin/env bash
# @description PG HA 切换后功能验收：CNPG 复制状态、应用链接、backend/api/front 关键接口、Windows 访问
# @author Tencent Hunyuan Hy
# @date 2027-01-01 16:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/84-verify-post-switch.sh
# @dependencies 83c 已更新端口转发服务（18080/15432/19902/19989）
set -u
CTX=kind-cilium-lab
NS=car-monit
ENV_FILE=/srv/env/wsl-prod.env
REDIS_CLI="kubectl --context $CTX -n $NS exec deploy/car-monit-redis -- redis-cli"

INT_TOKEN=$(grep -E '^TRAFFIC_INTERNAL_TOKEN=' "$ENV_FILE" | head -1 | cut -d= -f2-)
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)

pass=0; fail=0
chk() { local name="$1" cond="$2" detail="$3"; if [ "$cond" = "1" ]; then pass=$((pass+1)); echo "PASS $name | $detail"; else fail=$((fail+1)); echo "FAIL $name | $detail"; fi; }
json() { python3 -c "import json,sys;d=json.load(open('$1'));print(eval(sys.argv[1]))" "$2" 2>/dev/null; }

echo "===== 0. cluster & pods ====="
kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'NAME|api|backend|flink|pg-ha'

echo
echo "===== 1. CNPG replication and connections ====="
kubectl --context "$CTX" -n "$NS" exec car-monit-pg-ha-1 -c postgres -- psql -U postgres -d traffic -At -c "
select 'replica='||application_name||' state='||state||' sync='||sync_state||' sent='||sent_lsn||' replay='||replay_lsn from pg_stat_replication;
select 'sync_standby_names='||current_setting('synchronous_standby_names')||' synchronous_commit='||current_setting('synchronous_commit');
select coalesce(application_name,'-')||'|'||coalesce(client_addr::text,'local')||'|'||state||'|'||cnt from (select application_name, client_addr, state, count(*) cnt from pg_stat_activity where datname='traffic' group by 1,2,3) t order by 1;" 2>&1

echo
echo "===== 2. backend captcha+login+query (19989) ====="
curl -s -m 10 -o /tmp/h_cap.json -w '%{http_code}' "http://127.0.0.1:19989/captchaImage" > /tmp/h_cap.st
CAP_UUID=$(json /tmp/h_cap.json 'd.get("uuid")')
CAP_CODE=$($REDIS_CLI get "captcha_codes:$CAP_UUID" 2>/dev/null | tr -d '"')
st=$(curl -s -m 10 -o /tmp/h_login.json -w '%{http_code}' -H 'Content-Type: application/json' -X POST "http://127.0.0.1:19989/login" -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CAP_CODE\",\"uuid\":\"$CAP_UUID\",\"rememberMe\":false}")
TOKEN=$(json /tmp/h_login.json 'd.get("token")')
chk "backend captcha+login" "$([ "$st" = "200" ] && [ "$(json /tmp/h_login.json 'd.get("code")')" = "200" ] && [ -n "$TOKEN" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/h_login.json 'd.get("code")') token_len=${#TOKEN}"

be_get() { curl -s -m 20 -H "Authorization: Bearer $TOKEN" -o "$2" -w '%{http_code}' "http://127.0.0.1:19989$1"; }
st=$(be_get "/base/fitting/list?pageNum=1&pageSize=10" /tmp/h_fit.json)
chk "backend fitting list" "$([ "$st" = "200" ] && [ "$(json /tmp/h_fit.json 'd.get("code")')" = "200" ] && [ "$(json /tmp/h_fit.json 'len(d.get("rows",[]))')" -gt 0 ] && echo 1 || echo 0)" "http=$st total=$(json /tmp/h_fit.json 'd.get("total")') rows=$(json /tmp/h_fit.json 'len(d.get("rows",[]))')"
st=$(be_get "/base/snapshotflow/list?pageNum=1&pageSize=10" /tmp/h_flow.json)
chk "backend snapshotflow list" "$([ "$st" = "200" ] && [ "$(json /tmp/h_flow.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st total=$(json /tmp/h_flow.json 'd.get("total")')"

echo
echo "===== 3. api internal endpoints (19902) ====="
api_get() { curl -s -m 15 -H "X-Internal-Token: $INT_TOKEN" -o "$2" -w '%{http_code}' "http://127.0.0.1:19902$1"; }
st=$(api_get "/api/v1/internal/base/feerecords/list?pageNum=1&pageSize=10" /tmp/h_fee.json)
chk "api internal feerecords list" "$([ "$st" = "200" ] && [ "$(json /tmp/h_fee.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/h_fee.json 'd.get("code")') total=$(json /tmp/h_fee.json 'd.get("total")')"
st=$(api_get "/api/v1/internal/base/fitting/list?pageNum=1&pageSize=10" /tmp/h_afit.json)
chk "api internal fitting list" "$([ "$st" = "200" ] && [ "$(json /tmp/h_afit.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/h_afit.json 'd.get("code")') total=$(json /tmp/h_afit.json 'd.get("total")')"

echo
echo "===== 4. front proxy (18080) ====="
st=$(curl -s -m 10 -o /tmp/h_index.html -w '%{http_code}' "http://127.0.0.1:18080/")
chk "front / " "$([ "$st" = "200" ] && echo 1 || echo 0)" "http=$st bytes=$(wc -c < /tmp/h_index.html)"
st=$(curl -s -m 10 -H "Authorization: Bearer $TOKEN" -o /tmp/h_info.json -w '%{http_code}' "http://127.0.0.1:18080/prod-api/getInfo")
chk "front /prod-api getInfo" "$([ "$st" = "200" ] && [ "$(json /tmp/h_info.json 'd.get("code")')" = "200" ] && echo 1 || echo 0)" "http=$st code=$(json /tmp/h_info.json 'd.get("code")')"

echo
echo "===== 5. Windows access via port-forward ====="
WIN_CURL=/mnt/c/Windows/System32/curl.exe
if [ -x "$WIN_CURL" ]; then
  w1=$("$WIN_CURL" -s -m 8 -o NUL -w '%{http_code}' http://localhost:18080/)
  echo "windows front 18080 => $w1"
  w2=$("$WIN_CURL" -s -m 8 -o NUL -w '%{http_code}' http://localhost:18080/prod-api/captchaImage)
  echo "windows captcha via front => $w2"
fi

echo
echo "===== 6. TCP auth via host port-forward 15432 (CNPG rw) ====="
if command -v psql >/dev/null 2>&1; then
  out=$(PGPASSWORD="$PGPW" psql -h 127.0.0.1 -p 15432 -U postgres -d traffic -At -c "select 'tcp_15432_role='||case when pg_is_in_recovery() then 'standby' else 'primary' end||' server='||current_setting('server_version');" 2>&1)
  echo "$out"
  chk "psql 15432 primary" "$(echo "$out" | grep -q 'tcp_15432_role=primary' && echo 1 || echo 0)" "$out"
else
  echo "psql not installed on WSL host; skipped"
fi

echo
echo "===== 7. app error log summary ====="
for d in car-monit-api car-monit-backend car-monit-flink-cdc car-monit-flink-search-sync; do
  n=$(kubectl --context "$CTX" -n "$NS" logs "deploy/$d" --tail=1500 2>&1 | grep -acE 'ERROR|Exception')
  echo "$d error_lines=$n"
done

echo
echo "===== SUMMARY pass=$pass fail=$fail ====="
