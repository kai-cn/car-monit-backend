#!/usr/bin/env bash
# @description 复现 login 500：captchaImage → Redis 取验证码 → POST /login，并抓取 backend/redis 日志与 Pod 状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 20:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/99-repro-login500.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. pods & services ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'NAME|backend|api|redis'
echo "--- redis service endpoints ---"
kubectl --context "$CTX" -n "$NS" get endpoints car-monit-redis -o wide 2>&1

echo
echo "===== 2. redis ping & info (persistence) ====="
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli ping 2>&1
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli info persistence 2>&1 | grep -E 'aof_enabled|aof_last_bgrewrite_status|aof_last_write_status|rdb_last_bgsave_status|aof_rewrite_in_progress|loading' | head -10

echo
echo "===== 3. captchaImage ====="
curl -s -m 10 -o /tmp/l_cap.json -w 'http=%{http_code}\n' "http://127.0.0.1:19989/captchaImage"
head -c 200 /tmp/l_cap.json; echo
UUID=$(python3 -c "import json;print(json.load(open('/tmp/l_cap.json')).get('uuid',''))" 2>/dev/null)
echo "uuid=$UUID"
CODE=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli get "captcha_codes:$UUID" 2>/dev/null | tr -d '"\r')
echo "captcha_code_from_redis=$CODE"
echo "--- redis keys sample (captcha prefix) ---"
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli --scan --pattern 'captcha_codes:*' 2>/dev/null | head -5

echo
echo "===== 4. POST /login ====="
curl -s -m 15 -o /tmp/l_login.json -w 'http=%{http_code}\n' -H 'Content-Type: application/json' -X POST "http://127.0.0.1:19989/login" \
  -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CODE\",\"uuid\":\"$UUID\",\"rememberMe\":false}"
head -c 600 /tmp/l_login.json; echo

echo
echo "===== 5. backend log tail (errors from last 400 lines) ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-backend --tail=400 2>&1 | grep -aE 'ERROR|Exception|Caused by|at com\.ruoyi|at org\.|redis|Redis' | tail -40

echo
echo "===== 6. redis log tail ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-redis --tail=40 2>&1
