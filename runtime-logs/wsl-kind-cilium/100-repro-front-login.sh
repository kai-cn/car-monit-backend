#!/usr/bin/env bash
# @description 经 front 代理（18080/prod-api）复现登录：captchaImage → Redis 取码 → POST login，抓后端错误堆栈
# @author Tencent Hunyuan Hy
# @date 2027-01-01 20:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/100-repro-front-login.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
W=http://127.0.0.1:18080/prod-api

echo "===== 1. front /prod-api/captchaImage ====="
curl -s -m 10 -o /tmp/f_cap.json -w 'http=%{http_code}\n' "$W/captchaImage"
python3 -c "import json;d=json.load(open('/tmp/f_cap.json'));print('code=',d.get('code'),'uuid=',d.get('uuid'),'captchaEnabled=',d.get('captchaEnabled'),'msg=',d.get('msg'))" 2>&1

UUID=$(python3 -c "import json;print(json.load(open('/tmp/f_cap.json')).get('uuid',''))" 2>/dev/null)
CODE=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli get "captcha_codes:$UUID" 2>/dev/null | tr -d '"\r')
echo "uuid=$UUID code=$CODE"

echo
echo "===== 2. POST front /prod-api/login ====="
curl -s -m 15 -o /tmp/f_login.json -w 'http=%{http_code}\n' -H 'Content-Type: application/json' -X POST "$W/login" \
  -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CODE\",\"uuid\":\"$UUID\",\"rememberMe\":false}"
cat /tmp/f_login.json; echo

echo
echo "===== 3. backend log tail (last 150 lines, all) ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-backend --tail=150 2>&1 | tail -60

echo
echo "===== 4. direct backend /login with wrong code / expired code variants ====="
curl -s -m 10 -o /tmp/f_login2.json -w 'wrong_code_http=%{http_code}\n' -H 'Content-Type: application/json' -X POST "http://127.0.0.1:19989/login" \
  -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"9999\",\"uuid\":\"$UUID\",\"rememberMe\":false}"
cat /tmp/f_login2.json; echo

echo
echo "===== 5. backend log tail after tests ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-backend --tail=60 2>&1 | grep -aE 'ERROR|Exception|Caused by|login|logininfor|验证码|系统异常' | tail -25
