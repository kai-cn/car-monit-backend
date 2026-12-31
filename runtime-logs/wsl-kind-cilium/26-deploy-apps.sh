#!/usr/bin/env bash
# @description 在 kind 集群 car-monit 命名空间部署 api/backend：从 WSL 环境文件生成 Secret（不落仓库）、应用清单、等待就绪并冒烟验证
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/26-deploy-apps.sh
# @dependencies kind 集群 + Cilium、镜像已 kind load、/srv/env/wsl-prod.env 存在（root 600）
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
ENV_FILE=/srv/env/wsl-prod.env
TMP_ENV=/dev/shm/car-monit-env.$$
trap 'rm -f "$TMP_ENV"' EXIT

kubectl --context "$CTX" apply -f "$BASE/k8s/00-namespace.yaml"

echo "== create/update secret car-monit-env from $ENV_FILE =="
sudo cat "$ENV_FILE" > "$TMP_ENV"
chmod 600 "$TMP_ENV"
kubectl --context "$CTX" -n car-monit create secret generic car-monit-env \
  --from-env-file="$TMP_ENV" --dry-run=client -o yaml | kubectl --context "$CTX" apply -f - >/dev/null
rm -f "$TMP_ENV"
kubectl --context "$CTX" -n car-monit get secret car-monit-env -o jsonpath='{.type} keys={.data}' | sed -E 's/:"[^"]*"/:"***"/g'; echo

echo
echo "== apply deployments/services =="
kubectl --context "$CTX" apply -f "$BASE/k8s/10-api.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/11-backend.yaml"

echo
echo "== wait rollouts =="
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-api --timeout=240s
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-backend --timeout=300s

echo
echo "== pods/svc =="
kubectl --context "$CTX" -n car-monit get pods -o wide
kubectl --context "$CTX" -n car-monit get svc,deploy

echo
echo "== smoke: api via port-forward 19902 =="
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-api 19902:9902 >/tmp/pf-api.log 2>&1 &
PFA=$!
echo "== smoke: backend via port-forward 19989 =="
kubectl --context "$CTX" -n car-monit port-forward svc/car-monit-backend 19989:9989 >/tmp/pf-backend.log 2>&1 &
PFB=$!
sleep 4
for ep in / /health /base/vehicleweight/list; do
  out=$(curl -sS -m 8 -w ' HTTP=%{http_code}' "http://127.0.0.1:19902$ep" 2>&1 | tr '\n' ' ' | cut -c1-260)
  echo "api $ep => $out"
done
for ep in /captchaImage /getInfo; do
  out=$(curl -sS -m 8 -w ' HTTP=%{http_code}' "http://127.0.0.1:19989$ep" 2>&1 | tr '\n' ' ' | cut -c1-260)
  echo "backend $ep => $out"
done
WIN_CURL=/mnt/c/Windows/System32/curl.exe
if [ -x "$WIN_CURL" ]; then
  echo -n "Windows->api port-forward 19902 => "; "$WIN_CURL" -s -m 6 -o NUL -w 'HTTP=%{http_code}\n' http://localhost:19902/ || true
  echo -n "Windows->backend port-forward 19989 => "; "$WIN_CURL" -s -m 6 -o NUL -w 'HTTP=%{http_code}\n' http://localhost:19989/captchaImage || true
fi
kill $PFA $PFB 2>/dev/null || true

echo
echo "== pod logs (errors/started) =="
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-api --tail=400 2>&1 | grep -aE 'Started EcBusinessApiApplication|Tomcat started|ERROR|Exception' | tail -8 | cut -c1-220 || true
kubectl --context "$CTX" -n car-monit logs deploy/car-monit-backend --tail=400 2>&1 | grep -aE 'Started RuoYiApplication|Tomcat started|ERROR|Exception' | tail -8 | cut -c1-220 || true

echo
echo "== DB/Redis connection visibility =="
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select coalesce(application_name,'-'), client_addr, count(*) from pg_stat_activity where datname='traffic' group by 1,2 order by 3 desc" 2>&1 | head -10 || true
docker exec redis-single redis-cli CLIENT LIST 2>/dev/null | awk '{for(i=1;i<=NF;i++) if($i ~ /^addr=/) print $i}' | sed 's/addr=//' | cut -d: -f1 | sort | uniq -c | head -10 || true
free -h
