#!/usr/bin/env bash
# @description 应用在线的 Redis 故障切换演练：强杀主库 Pod，观察 Sentinel 切主与 backend(登录)/api 自动恢复耗时
# @author Tencent Hunyuan Hy
# @date 2027-01-02 01:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/128-redis-live-failover-with-apps.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
INT_TOKEN=$(grep -E '^TRAFFIC_INTERNAL_TOKEN=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)

master_ip() { kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 --raw SENTINEL get-master-addr-by-name car-monit-master 2>/dev/null | head -1 | tr -d '\r'; }
pod_by_ip() { kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers 2>/dev/null | awk -v ip="$1" '$6==ip {print $1}'; }
try_login() {
  curl -s -m 5 -o /tmp/lf_cap.json "http://127.0.0.1:19989/captchaImage" 2>/dev/null
  local uuid code st tok
  uuid=$(python3 -c "import json;print(json.load(open('/tmp/lf_cap.json')).get('uuid',''))" 2>/dev/null)
  [ -z "$uuid" ] && return 1
  local mip mpod
  mip=$(master_ip); mpod=$(pod_by_ip "$mip")
  [ -z "$mpod" ] && return 1
  # 验证码在 Redis 中是 JSON 字符串（带引号，如 "7"），需去掉引号再提交
  code=$(kubectl --context "$CTX" -n "$NS" exec "$mpod" -c redis -- timeout 3 redis-cli --raw GET "captcha_codes:$uuid" 2>/dev/null | tr -d '\r"' )
  [ -z "$code" ] && return 1
  curl -s -m 6 -o /tmp/lf_login.json -H 'Content-Type: application/json' -X POST "http://127.0.0.1:19989/login" \
    -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$code\",\"uuid\":\"$uuid\",\"rememberMe\":false}" >/dev/null 2>&1
  python3 -c "import json,sys;d=json.load(open('/tmp/lf_login.json'));sys.exit(0 if d.get('code')==200 and d.get('token') else 1)" 2>/dev/null
}
try_api() {
  local st
  st=$(curl -s -m 6 -o /tmp/lf_api.json -w '%{http_code}' -H "X-Internal-Token: $INT_TOKEN" "http://127.0.0.1:19902/api/v1/internal/base/fitting/list?pageNum=1&pageSize=5" 2>/dev/null)
  [ "$st" = "200" ] && python3 -c "import json,sys;d=json.load(open('/tmp/lf_api.json'));sys.exit(0 if d.get('code')==200 else 1)" 2>/dev/null
}

MIP=$(master_ip); MPOD=$(pod_by_ip "$MIP")
echo "pre_failover master=$MPOD ip=$MIP"
echo "pre_check: login=$(try_login && echo ok || echo fail) api=$(try_api && echo ok || echo fail)"

echo "===== kill master pod $MPOD ====="
t0=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$MPOD" --force --grace-period=0 2>&1 | tail -1

login_ok_at=""; api_ok_at=""; new_master=""
for i in $(seq 1 60); do
  now=$(( $(date +%s) - t0 ))
  ip=$(master_ip)
  p=$(pod_by_ip "$ip")
  if [ -n "$ip" ] && [ "$ip" != "$MIP" ] && [ -z "$new_master" ]; then
    role=$(kubectl --context "$CTX" -n "$NS" exec "$p" -c redis -- redis-cli ROLE 2>/dev/null | head -1 | tr -d '\r' 2>/dev/null)
    if [ "$role" = "master" ]; then new_master="$p"; echo "[${now}s] new_master=$p ip=$ip"; fi
  fi
  lo="no"; ao="no"
  if try_login; then lo="yes"; [ -z "$login_ok_at" ] && login_ok_at="$now"; fi
  if try_api; then ao="yes"; [ -z "$api_ok_at" ] && api_ok_at="$now"; fi
  echo "[${now}s] sentinel_master=$ip($p) login=$lo api=$ao"
  if [ -n "$login_ok_at" ] && [ -n "$api_ok_at" ] && [ -n "$new_master" ]; then break; fi
  sleep 3
done
echo "===== result ====="
echo "new_master=${new_master:-none} login_recovered_at=${login_ok_at:-never}s api_recovered_at=${api_ok_at:-never}s"
echo "===== final pods ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis-ha|redis-sentinel|car-monit-backend|car-monit-api'
