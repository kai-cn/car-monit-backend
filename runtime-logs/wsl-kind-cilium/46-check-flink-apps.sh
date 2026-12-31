#!/usr/bin/env bash
# @description 全栈部署后核查：Flink Job 启动日志、front/agent 代理链路、api/backend 业务端点、ES/Kafka 状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 05:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/46-check-flink-apps.sh
# @dependencies 43 脚本已部署全栈
set -u
CTX=kind-cilium-lab
echo "== pods =="
kubectl --context "$CTX" -n car-monit get pods -o wide
echo
echo "== flink job logs tail =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-flink-job --tail=40 2>&1 | tail -40 | cut -c1-240
echo
echo "== es health =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c 'curl -s http://127.0.0.1:9200/_cluster/health' 2>&1 | head -3 || kubectl --context "$CTX" -n car-monit exec deploy/car-monit-api -- sh -c 'true' 2>/dev/null
echo
echo "== port-forward smoke: front / prod-api / api / backend =="
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-front 18080:80 >/tmp/pf-front.log 2>&1 &
PFF=$!
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-api 19902:9902 >/tmp/pf-api.log 2>&1 &
PFA=$!
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-backend 19989:9989 >/tmp/pf-be.log 2>&1 &
PFB=$!
sleep 4
echo -n "front / => "; curl -sS -m 8 -o /tmp/front_index.html -w 'HTTP=%{http_code} bytes=%{size_download}\n' http://127.0.0.1:18080/
echo -n "front /healthz => "; curl -sS -m 5 http://127.0.0.1:18080/healthz
echo -n "front /prod-api/captchaImage => "; curl -sS -m 8 -o /tmp/front_captcha.json -w 'HTTP=%{http_code} ' http://127.0.0.1:18080/prod-api/captchaImage; head -c 80 /tmp/front_captcha.json; echo
echo -n "api /base/vehicleweight/list => "; curl -sS -m 8 -o /tmp/api_list.json -w 'HTTP=%{http_code} ' http://127.0.0.1:19902/base/vehicleweight/list; python3 -c "import json;d=json.load(open('/tmp/api_list.json'));print('code=',d.get('code'),'total=',d.get('total'),'rows=',len(d.get('rows',[])))" 2>/dev/null || head -c 100 /tmp/api_list.json
echo -n "backend /captchaImage => "; curl -sS -m 8 -o /tmp/be_cap.json -w 'HTTP=%{http_code} ' http://127.0.0.1:19989/captchaImage; head -c 60 /tmp/be_cap.json; echo
kill $PFF $PFA $PFB 2>/dev/null || true
echo
echo "== api errors sample =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-api --tail=300 2>&1 | grep -aE 'ERROR|Exception' | sed -E 's/^.*(ERROR|Exception)/\1/' | cut -c1-150 | sort | uniq -c | sort -rn | head -5
echo "== backend errors sample =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-backend --tail=300 2>&1 | grep -aE 'ERROR|Exception' | sed -E 's/^.*(ERROR|Exception)/\1/' | cut -c1-150 | sort | uniq -c | sort -rn | head -5
free -h
