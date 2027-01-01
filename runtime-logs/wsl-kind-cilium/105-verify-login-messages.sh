#!/usr/bin/env bash
# @description 滚动更新完成后验证 login 失败文案（验证码错误/失效、密码错误）与正常登录
# @author Tencent Hunyuan Hy
# @date 2027-01-01 21:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/105-verify-login-messages.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
W=http://127.0.0.1:19989

echo "===== 0. scale backend to 1 (WSL memory) & wait ====="
kubectl --context "$CTX" -n "$NS" scale deploy car-monit-backend --replicas=1 2>&1
sleep 5
kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-backend -o wide 2>&1
echo -n "backend_captcha_http="; curl -s -m 8 -o /tmp/w_cap.json -w '%{http_code}\n' "$W/captchaImage"

echo
echo "--- 4.1 wrong captcha ---"
UUID=$(python3 -c "import json;print(json.load(open('/tmp/w_cap.json')).get('uuid',''))" 2>/dev/null)
curl -s -m 10 -H 'Content-Type: application/json' -X POST "$W/login" -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"9999\",\"uuid\":\"$UUID\",\"rememberMe\":false}"; echo

echo "--- 4.2 unknown/expired captcha uuid ---"
curl -s -m 10 -H 'Content-Type: application/json' -X POST "$W/login" -d '{"username":"admin","password":"Admin@12345","code":"1","uuid":"no-such-uuid","rememberMe":false}'; echo

echo "--- 4.3 wrong password with valid captcha ---"
curl -s -m 10 -o /tmp/w_cap2.json "$W/captchaImage"
U2=$(python3 -c "import json;print(json.load(open('/tmp/w_cap2.json')).get('uuid',''))" 2>/dev/null)
C2=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli get "captcha_codes:$U2" 2>/dev/null | tr -d '"\r')
curl -s -m 10 -H 'Content-Type: application/json' -X POST "$W/login" -d "{\"username\":\"admin\",\"password\":\"WrongPass@1\",\"code\":\"$C2\",\"uuid\":\"$U2\",\"rememberMe\":false}"; echo

echo "--- 4.4 correct captcha + password ---"
curl -s -m 10 -o /tmp/w_cap3.json "$W/captchaImage"
U3=$(python3 -c "import json;print(json.load(open('/tmp/w_cap3.json')).get('uuid',''))" 2>/dev/null)
C3=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli get "captcha_codes:$U3" 2>/dev/null | tr -d '"\r')
curl -s -m 10 -H 'Content-Type: application/json' -X POST "$W/login" -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$C3\",\"uuid\":\"$U3\",\"rememberMe\":false}" | head -c 160; echo

echo
echo "--- backend handler log lines ---"
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-backend --tail=200 2>&1 | grep -aE '业务异常|发生未知异常' | tail -6
