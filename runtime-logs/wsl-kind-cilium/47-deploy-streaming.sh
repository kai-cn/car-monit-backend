#!/usr/bin/env bash
# @description 部署 OutboxRelay（flink-cdc）与 SearchSyncJob 并做 front/api/backend 端点冒烟（含验证码字体修复确认）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 05:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/47-deploy-streaming.sh
# @dependencies 43 脚本已部署核心全栈
set -u
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "== apply outbox relay & search sync =="
kubectl --context "$CTX" apply -f "$BASE/k8s/41-flink-cdc.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/42-flink-search-sync.yaml"
sleep 10
kubectl --context "$CTX" -n car-monit get pods -l app=car-monit-flink-cdc,app=car-monit-flink-search-sync -o wide 2>/dev/null || kubectl --context "$CTX" -n car-monit get pods -o wide | grep -E 'cdc|search-sync'
echo
echo "== cdc logs tail =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-cdc --tail=15 2>&1 | tail -12 | cut -c1-220
echo
echo "== search-sync logs tail =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-search-sync --tail=20 2>&1 | tail -15 | cut -c1-220

echo
echo "== smoke front/api/backend =="
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-front 18080:80 >/tmp/pf-front.log 2>&1 &
PFF=$!
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-api 19902:9902 >/tmp/pf-api.log 2>&1 &
PFA=$!
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-backend 19989:9989 >/tmp/pf-be.log 2>&1 &
PFB=$!
sleep 4
echo -n "front /prod-api/captchaImage => "; curl -sS -m 8 -o /tmp/front_cap.json -w 'HTTP=%{http_code} ' http://127.0.0.1:18080/prod-api/captchaImage; head -c 90 /tmp/front_cap.json; echo
echo -n "backend /captchaImage => "; curl -sS -m 8 -o /tmp/be_cap.json -w 'HTTP=%{http_code} ' http://127.0.0.1:19989/captchaImage; head -c 90 /tmp/be_cap.json; echo
echo -n "backend /getInfo => "; curl -sS -m 8 -o /tmp/be_info.json -w 'HTTP=%{http_code} ' http://127.0.0.1:19989/getInfo; head -c 100 /tmp/be_info.json; echo
echo -n "api /base/vehicleweight/list => "; curl -sS -m 8 -o /tmp/api_list.json -w 'HTTP=%{http_code} ' http://127.0.0.1:19902/base/vehicleweight/list; python3 -c "import json;d=json.load(open('/tmp/api_list.json'));print('code=',d.get('code'),'total=',d.get('total'))" 2>/dev/null || head -c 100 /tmp/api_list.json
kill $PFF $PFA $PFB 2>/dev/null || true
echo
free -h
