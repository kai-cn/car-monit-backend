#!/usr/bin/env bash
# @description 故障切换后手动核对 backend 登录链路：captchaImage 写入 Sentinel 主库？从新主读码并登录？抓 backend 日志
# @author Tencent Hunyuan Hy
# @date 2027-01-02 01:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/129-check-login-now.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

MIP=$(kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 --raw SENTINEL get-master-addr-by-name car-monit-master 2>/dev/null | head -1 | tr -d '\r')
MPOD=$(kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers | awk -v ip="$MIP" '$6==ip {print $1}')
echo "master_ip=$MIP pod=$MPOD"

echo "===== 1. captchaImage via backend 19989 ====="
curl -s -m 8 -o /tmp/n_cap.json -w 'http=%{http_code}\n' http://127.0.0.1:19989/captchaImage
head -c 160 /tmp/n_cap.json; echo
UUID=$(python3 -c "import json;print(json.load(open('/tmp/n_cap.json')).get('uuid',''))" 2>/dev/null)
echo "uuid=$UUID"
echo "key_exists_on_master=$(kubectl --context "$CTX" -n "$NS" exec "$MPOD" -c redis -- redis-cli EXISTS "captcha_codes:$UUID" 2>/dev/null | tr -d '\r')"
RAW=$(kubectl --context "$CTX" -n "$NS" exec "$MPOD" -c redis -- redis-cli --raw GET "captcha_codes:$UUID" 2>/dev/null | tr -d '\r')
echo "raw_value=[$RAW]"
CODE=$(python3 -c "import json,sys;v=open('/dev/stdin').read().strip();print(json.loads(v) if v.startswith('\"') else v)" <<< "$RAW" 2>/dev/null || echo "$RAW")
echo "parsed_code=[$CODE]"

echo "===== 2. login ====="
curl -s -m 10 -H 'Content-Type: application/json' -X POST http://127.0.0.1:19989/login -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CODE\",\"uuid\":\"$UUID\",\"rememberMe\":false}" | head -c 200; echo

echo "===== 3. backend recent logs around captcha/login ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-backend --tail=120 2>&1 | grep -aE 'captcha|login|ERROR|Exception|TraceId' | tail -20

echo "===== 4. redis master clients from backend ip ====="
BIP=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-backend -o jsonpath='{.items[0].status.podIP}' 2>/dev/null)
echo "backend_ip=$BIP"
kubectl --context "$CTX" -n "$NS" exec "$MPOD" -c redis -- redis-cli CLIENT LIST 2>/dev/null | tr -d '\r' | grep -E "$BIP" | head -3 || true
echo "all client ip counts:"
kubectl --context "$CTX" -n "$NS" exec "$MPOD" -c redis -- redis-cli CLIENT LIST 2>/dev/null | tr -d '\r' | awk '{print $2}' | cut -d: -f1 | sed 's/addr=//' | sort | uniq -c
