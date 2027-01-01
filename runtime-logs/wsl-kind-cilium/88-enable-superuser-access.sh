#!/usr/bin/env bash
# @description 开启 CNPG 超级用户访问（enableSuperuserAccess: true），等待 operator 同步 postgres 口令并恢复应用连接
# @author Tencent Hunyuan Hy
# @date 2027-01-01 18:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/88-enable-superuser-access.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)

echo "===== 1. apply manifest with enableSuperuserAccess ====="
kubectl --context "$CTX" apply -f "$BASE/k8s/70-cnpg.yaml" 2>&1
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='enableSuperuserAccess={.spec.enableSuperuserAccess}{"\n"}' 2>&1

echo "===== 2. wait postgres password synced by operator (up to 90s) ====="
ok=0
for i in $(seq 1 18); do
  prim=$(kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.status.currentPrimary}' 2>/dev/null)
  hp=$(kubectl --context "$CTX" -n "$NS" exec "$prim" -c postgres -- psql -U postgres -d traffic -At -c "select (rolpassword is not null)::text from pg_authid where rolname='postgres';" 2>/dev/null | tr -d '\r')
  echo "[$i] primary=$prim postgres_has_pw=$hp"
  if [ "$hp" = "true" ]; then ok=1; break; fi
  sleep 5
done

echo "===== 3. verify TCP auth via -rw ====="
if [ "$ok" = "1" ]; then
  kubectl --context "$CTX" -n "$NS" exec "$prim" -c postgres -- env PGPASSWORD="$PGPW" psql -h "$CL-rw" -U postgres -d traffic -At -c "select 'rw_postgres_ok';" 2>&1
else
  echo "FAILED: postgres password not synced"
fi

echo "===== 4. verify apps recovered (retry up to 60s) ====="
REDIS_CLI="kubectl --context $CTX -n $NS exec deploy/car-monit-redis -- redis-cli"
for attempt in $(seq 1 12); do
  cap_st=$(curl -s -m 8 -o /tmp/e_cap.json -w '%{http_code}' "http://127.0.0.1:19989/captchaImage")
  uuid=$(python3 -c "import json;print(json.load(open('/tmp/e_cap.json')).get('uuid',''))" 2>/dev/null)
  code=$($REDIS_CLI get "captcha_codes:$uuid" 2>/dev/null | tr -d '"')
  st=$(curl -s -m 8 -o /tmp/e_login.json -w '%{http_code}' -H 'Content-Type: application/json' -X POST "http://127.0.0.1:19989/login" -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$code\",\"uuid\":\"$uuid\",\"rememberMe\":false}")
  token=$(python3 -c "import json;print(json.load(open('/tmp/e_login.json')).get('token',''))" 2>/dev/null)
  echo "[$attempt] captcha=$cap_st login_http=$st token_len=${#token}"
  [ -n "$token" ] && break
  sleep 5
done
if [ -n "${token:-}" ]; then
  st=$(curl -s -m 15 -H "Authorization: Bearer $token" -o /tmp/e_fit.json -w '%{http_code}' "http://127.0.0.1:19989/base/fitting/list?pageNum=1&pageSize=10")
  total=$(python3 -c "import json;print(json.load(open('/tmp/e_fit.json')).get('total'))" 2>/dev/null)
  echo "backend fitting list: http=$st total=$total"
fi
INT_TOKEN=$(grep -E '^TRAFFIC_INTERNAL_TOKEN=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)
st=$(curl -s -m 15 -H "X-Internal-Token: $INT_TOKEN" -o /tmp/e_api.json -w '%{http_code}' "http://127.0.0.1:19902/api/v1/internal/base/fitting/list?pageNum=1&pageSize=10")
code=$(python3 -c "import json;print(json.load(open('/tmp/e_api.json')).get('code'))" 2>/dev/null)
echo "api internal fitting: http=$st code=$code"

echo "===== 5. cnpg connections ====="
kubectl --context "$CTX" -n "$NS" exec "$prim" -c postgres -- psql -U postgres -d traffic -At -c "select coalesce(application_name,'-')||'|'||coalesce(client_addr::text,'local')||'|'||state||'|'||cnt from (select application_name, client_addr, state, count(*) cnt from pg_stat_activity where datname='traffic' group by 1,2,3) t order by 1;" 2>&1
