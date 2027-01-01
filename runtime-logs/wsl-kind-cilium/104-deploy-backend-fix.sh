#!/usr/bin/env bash
# @description 加载新 backend 镜像并滚动更新，验证登录失败文案（验证码失效/错误、密码错误）与正常登录
# @author Tencent Hunyuan Hy
# @date 2027-01-01 21:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/104-deploy-backend-fix.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
TAG=jib-656be1f3

echo "===== 1. kind load new backend image ====="
kind load docker-image "car-monit/backend:${TAG}" --name cilium-lab 2>&1 | tail -2

echo "===== 2. apply updated deployment (replicas=1 for WSL memory) ====="
sed 's/^  replicas: 2$/  replicas: 1/' "$BASE/k8s/11-backend.yaml" | kubectl --context "$CTX" apply -f - 2>&1
kubectl --context "$CTX" -n "$NS" rollout status deploy/car-monit-backend --timeout=180s 2>&1

echo "===== 3. pod & image ====="
kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-backend -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get deploy car-monit-backend -o jsonpath='{.spec.template.spec.containers[0].image}{"\n"}'

echo "===== 4. verify login messages ====="
sleep 3
W=http://127.0.0.1:19989
curl -s -m 10 -o /tmp/v_cap.json "$W/captchaImage"
UUID=$(python3 -c "import json;print(json.load(open('/tmp/v_cap.json')).get('uuid',''))")
CODE=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli get "captcha_codes:$UUID" 2>/dev/null | tr -d '"\r')
echo "--- 4.1 wrong captcha ---"
curl -s -m 10 -H 'Content-Type: application/json' -X POST "$W/login" -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"9999\",\"uuid\":\"$UUID\",\"rememberMe\":false}"; echo
echo "--- 4.2 expired/unknown captcha uuid ---"
curl -s -m 10 -H 'Content-Type: application/json' -X POST "$W/login" -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"1\",\"uuid\":\"no-such-uuid\",\"rememberMe\":false}"; echo
echo "--- 4.3 wrong password with valid captcha ---"
curl -s -m 10 -o /tmp/v_cap2.json "$W/captchaImage"
U2=$(python3 -c "import json;print(json.load(open('/tmp/v_cap2.json')).get('uuid',''))")
C2=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli get "captcha_codes:$U2" 2>/dev/null | tr -d '"\r')
curl -s -m 10 -H 'Content-Type: application/json' -X POST "$W/login" -d "{\"username\":\"admin\",\"password\":\"WrongPass@1\",\"code\":\"$C2\",\"uuid\":\"$U2\",\"rememberMe\":false}"; echo
echo "--- 4.4 correct captcha + password ---"
curl -s -m 10 -o /tmp/v_cap3.json "$W/captchaImage"
U3=$(python3 -c "import json;print(json.load(open('/tmp/v_cap3.json')).get('uuid',''))")
C3=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli get "captcha_codes:$U3" 2>/dev/null | tr -d '"\r')
curl -s -m 10 -H 'Content-Type: application/json' -X POST "$W/login" -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$C3\",\"uuid\":\"$U3\",\"rememberMe\":false}" | head -c 160; echo
