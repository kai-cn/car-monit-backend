#!/usr/bin/env bash
# @description api/backend 在 Kind 中部署后的综合验收：Pod/Service、跨服务 DNS 调用、DB/Redis 连接、端点冒烟、日志摘要
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/28-verify-apps.sh
# @dependencies 26 脚本已部署成功
set -u
CTX=kind-cilium-lab
OUT=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/apps-report.txt
{
echo "===== car-monit api/backend Kind deployment verification $(date '+%F %T') ====="
echo
echo "## pods/deploy/svc/endpoints"
kubectl --context "$CTX" -n car-monit get deploy,pods,svc,endpoints -o wide
echo
echo "## pod images & env sources"
kubectl --context "$CTX" -n car-monit get pods -o jsonpath='{range .items[*]}{.metadata.name}{" image="}{.spec.containers[0].image}{" node="}{.spec.nodeName}{"\n"}{end}'
echo
echo "## cross-service ClusterIP/DNS test (from inside pods, bash /dev/tcp)"
echo "--- api pod -> backend:9989 /captchaImage"
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-api -- bash -c \
  "exec 3<>/dev/tcp/car-monit-backend/9989; printf 'GET /captchaImage HTTP/1.0\r\nHost: car-monit-backend\r\n\r\n' >&3; timeout 8 head -c 100 <&3" 2>&1 | head -3
echo
echo "--- backend pod -> api:9902 /base/vehicleweight/list (first bytes)"
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-backend -- bash -c \
  "exec 3<>/dev/tcp/car-monit-api/9902; printf 'GET /base/vehicleweight/list HTTP/1.0\r\nHost: car-monit-api\r\n\r\n' >&3; timeout 10 head -c 140 <&3" 2>&1 | head -3
echo
echo "## api startup & errors"
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-api --tail=800 2>&1 | grep -aE 'Started EcBusinessApiApplication|Tomcat started' | tail -2
echo "api error classes:"
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-api --tail=1500 2>&1 | grep -aE 'ERROR|Exception' | sed -E 's/^.*(ERROR|Exception)/\1/' | cut -c1-160 | sort | uniq -c | sort -rn | head -8
echo
echo "## backend startup & errors"
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-backend --tail=800 2>&1 | grep -aE 'Started RuoYiApplication|Tomcat started' | tail -2
echo "backend error classes:"
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-backend --tail=1500 2>&1 | grep -aE 'ERROR|Exception' | sed -E 's/^.*(ERROR|Exception)/\1/' | cut -c1-160 | sort | uniq -c | sort -rn | head -8
echo
echo "## smoke via port-forward"
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-api 19902:9902 >/tmp/pf-api.log 2>&1 &
PFA=$!
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-backend 19989:9989 >/tmp/pf-backend.log 2>&1 &
PFB=$!
sleep 4
echo -n "api  /base/vehicleweight/list => "
curl -sS -m 8 -o /tmp/api_ep.json -w 'HTTP=%{http_code} ' "http://127.0.0.1:19902/base/vehicleweight/list"
python3 - <<'PY' 2>/dev/null || head -c 120 /tmp/api_ep.json
import json
d=json.load(open('/tmp/api_ep.json'))
print(f"code={d.get('code')} total={d.get('total')} rows={len(d.get('rows',[]))} msg={d.get('msg')}")
PY
echo -n "backend /captchaImage => "
curl -sS -m 8 -o /tmp/bk_cap.json -w 'HTTP=%{http_code} ' "http://127.0.0.1:19989/captchaImage"
head -c 60 /tmp/bk_cap.json; echo
echo -n "backend /getInfo => "
curl -sS -m 8 -o /tmp/bk_info.json -w 'HTTP=%{http_code} ' "http://127.0.0.1:19989/getInfo"
head -c 120 /tmp/bk_info.json; echo
WIN_CURL=/mnt/c/Windows/System32/curl.exe
if [ -x "$WIN_CURL" ]; then
  echo -n "Windows->api(19902) /base/vehicleweight/list => "
  "$WIN_CURL" -s -m 8 -o NUL -w 'HTTP=%{http_code}\n' "http://localhost:19902/base/vehicleweight/list"
  echo -n "Windows->backend(19989) /captchaImage => "
  "$WIN_CURL" -s -m 8 -o NUL -w 'HTTP=%{http_code}\n' "http://localhost:19989/captchaImage"
fi
kill $PFA $PFB 2>/dev/null || true
echo
echo "## DB (cmt-pg18) connections by app_name"
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select coalesce(application_name,'-'), client_addr, state, count(*) from pg_stat_activity where datname='traffic' group by 1,2,3 order by 4 desc" 2>&1 | head -10
echo
echo "## Redis clients by client addr"
docker exec redis-single redis-cli CLIENT LIST 2>/dev/null | grep -oE 'addr=[0-9.]+' | cut -d= -f2 | sort | uniq -c | head -10
echo
echo "## memory"
free -h
} 2>&1 | tee "$OUT"
