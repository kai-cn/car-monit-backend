#!/usr/bin/env bash
# @description Redis TLS + 主机名端点切换收尾：加载 flink:kind-ha 镜像、更新 configmap(SSL) 与应用清单、重建 TLS Cluster、滚动重启并验证登录/接口
# @author Tencent Hunyuan Hy
# @date 2027-01-02 06:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/154-redis-tls-cutover.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
ENV_FILE=/srv/env/wsl-prod.env

echo "===== 1. load flink:kind-ha image & ensure secrets/tls certs ====="
bash "$BASE/152-gen-redis-tls.sh" >/tmp/gen-redis-tls.log 2>&1 || { cat /tmp/gen-redis-tls.log; exit 1; }
kind load docker-image car-monit/flink-tools:kind-ha --name cilium-lab 2>&1 | tail -1

echo "===== 2. rewrite configmap (cluster + TLS) ====="
NODES="redis-cluster-0.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-1.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-2.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-3.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-4.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-5.redis-cluster-headless.car-monit.svc.cluster.local:6379"
kubectl --context "$CTX" -n "$NS" create configmap redis-client-config \
  --from-literal=SPRING_DATA_REDIS_CLUSTER_NODES="$NODES" \
  --from-literal=TRAIL_REDIS_CLUSTER_NODES="$NODES" \
  --from-literal=TRAIL_REDIS_ENABLED=true \
  --from-literal=SPRING_DATA_REDIS_SSL_ENABLED=true \
  --from-literal=TRAIL_REDIS_SSL_ENABLED=true \
  --dry-run=client -o yaml | kubectl --context "$CTX" -n "$NS" apply -f - 2>&1

echo "===== 3. rebuild TLS+hostname cluster (fresh) ====="
bash "$BASE/153-bootstrap-tls-cluster.sh" 2>&1 | tail -35

echo "===== 4. apply apps & rollout restart ====="
tr -d '\r' < "$BASE/k8s/10-api.yaml" | sed 's/^  replicas: 2$/  replicas: 1/' | kubectl --context "$CTX" apply -f - 2>&1 | grep -E 'deployment' || true
tr -d '\r' < "$BASE/k8s/11-backend.yaml" | sed 's/^  replicas: 2$/  replicas: 1/' | kubectl --context "$CTX" apply -f - 2>&1 | grep -E 'deployment' || true
tr -d '\r' < "$BASE/k8s/40-flink-job.yaml" | kubectl --context "$CTX" apply -f - 2>&1 | grep -E 'deployment' || true
for d in car-monit-api car-monit-backend car-monit-flink-job; do
  kubectl --context "$CTX" -n "$NS" rollout restart "deploy/$d" >/dev/null 2>&1
done
for d in car-monit-api car-monit-backend car-monit-flink-job; do
  echo "--- $d"
  kubectl --context "$CTX" -n "$NS" rollout status "deploy/$d" --timeout=240s 2>&1 | tail -1
done

echo "===== 5. probes ====="
sleep 8
echo -n "backend_captcha="; curl -s -m 10 -o /tmp/tls_cap.json -w '%{http_code}\n' http://127.0.0.1:19989/captchaImage
UUID=$(python3 -c "import json;print(json.load(open('/tmp/tls_cap.json')).get('uuid',''))" 2>/dev/null)
RAW=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -c redis -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --raw GET captcha_codes:$UUID" 2>/dev/null | tr -d '\r')
CODE=$(echo "$RAW" | tr -d '"')
echo "captcha_in_tls_cluster=[$CODE]"
echo -n "backend_login="; curl -s -m 10 -H 'Content-Type: application/json' -X POST http://127.0.0.1:19989/login -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CODE\",\"uuid\":\"$UUID\",\"rememberMe\":false}" | head -c 90; echo
INT_TOKEN=$(grep -E '^TRAFFIC_INTERNAL_TOKEN=' "$ENV_FILE" | head -1 | cut -d= -f2-)
echo -n "api_fitting="; curl -s -m 12 -H "X-Internal-Token: $INT_TOKEN" "http://127.0.0.1:19902/api/v1/internal/base/fitting/list?pageNum=1&pageSize=5" | head -c 90; echo
echo -n "front="; curl -s -m 8 -o /dev/null -w '%{http_code}\n' http://127.0.0.1:18080/
echo "--- flink-job recent redis errors ---"
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-job --tail=80 2>&1 | grep -aiE 'redis|exception|error' | grep -avE 'GET_TELEMETRY|UnsupportedVersion' | tail -6 || true
