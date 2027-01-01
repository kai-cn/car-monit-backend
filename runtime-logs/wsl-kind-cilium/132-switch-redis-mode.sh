#!/usr/bin/env bash
# @description Redis 运行模式统一切换：cluster(生产 6 节点 Cluster) | single(本地开发单节点)，统一维护 ConfigMap/Secret 并滚动重启 api/backend/flink 后验证登录与接口
# @author Tencent Hunyuan Hy
# @date 2027-01-02 02:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/132-switch-redis-mode.sh cluster|single
# @dependencies 已执行 131 创建 redis-cluster 并生成 REDIS_PASSWORD；镜像 api:jib-cb69a3ff、flink-tools:kind-cluster 已在宿主 docker
set -u
MODE="${1:-}"
if [ "$MODE" != "cluster" ] && [ "$MODE" != "single" ]; then
  echo "usage: $0 cluster|single"; exit 2
fi
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
ENV_FILE=/srv/env/wsl-prod.env
PW=$(grep '^REDIS_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)
[ -z "$PW" ] && { echo "REDIS_PASSWORD missing in $ENV_FILE"; exit 1; }

echo "===== 1. ensure auth secrets ====="
kubectl --context "$CTX" -n "$NS" create secret generic redis-auth --from-literal=password="$PW" --dry-run=client -o yaml | kubectl --context "$CTX" -n "$NS" apply -f - >/dev/null 2>&1
kubectl --context "$CTX" -n "$NS" create secret generic redis-client-auth --from-literal=SPRING_DATA_REDIS_PASSWORD="$PW" --from-literal=TRAIL_REDIS_PASSWORD="$PW" --dry-run=client -o yaml | kubectl --context "$CTX" -n "$NS" apply -f - >/dev/null 2>&1

echo "===== 2. write redis-client-config for mode=$MODE ====="
rm -f /tmp/redis-client-config.yaml
if [ "$MODE" = "cluster" ]; then
  NODES="redis-cluster-0.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-1.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-2.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-3.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-4.redis-cluster-headless.car-monit.svc.cluster.local:6379,redis-cluster-5.redis-cluster-headless.car-monit.svc.cluster.local:6379"
  kubectl --context "$CTX" -n "$NS" create configmap redis-client-config \
    --from-literal=SPRING_DATA_REDIS_CLUSTER_NODES="$NODES" \
    --from-literal=TRAIL_REDIS_CLUSTER_NODES="$NODES" \
    --from-literal=TRAIL_REDIS_ENABLED=true \
    --from-literal=SPRING_DATA_REDIS_SSL_ENABLED=true \
    --from-literal=TRAIL_REDIS_SSL_ENABLED=true \
    --dry-run=client -o yaml | kubectl --context "$CTX" -n "$NS" apply -f - 2>&1
  echo "--- start cluster, stop sentinel/ha/single ---"
  kubectl --context "$CTX" apply -f "$BASE/k8s/21c-redis-cluster.yaml" >/dev/null 2>&1
  kubectl --context "$CTX" -n "$NS" scale statefulset redis-cluster --replicas=6 2>&1
  kubectl --context "$CTX" -n "$NS" scale statefulset redis-ha --replicas=0 2>&1 || true
  kubectl --context "$CTX" -n "$NS" scale statefulset redis-sentinel --replicas=0 2>&1 || true
  kubectl --context "$CTX" -n "$NS" scale deploy car-monit-redis --replicas=0 2>&1 || true
  kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod -l app=redis-cluster --timeout=180s 2>&1 | tail -2
  # 集群从 0 副本恢复时 Pod IP 变化、nodes.conf 仍是旧 IP：全互为 CLUSTER MEET 刷新地址，等待 cluster_state=ok
  bash "$BASE/136-repair-cluster-meet.sh" >/tmp/redis-cluster-meet.log 2>&1 || true
  sleep 4
  echo "cluster_state=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER INFO' 2>/dev/null | tr -d '\r' | grep ^cluster_state:)"
else
  kubectl --context "$CTX" -n "$NS" create configmap redis-client-config \
    --from-literal=SPRING_DATA_REDIS_HOST=car-monit-redis \
    --from-literal=SPRING_DATA_REDIS_PORT=6379 \
    --from-literal=TRAIL_REDIS_HOST=car-monit-redis \
    --from-literal=TRAIL_REDIS_PORT=6379 \
    --from-literal=TRAIL_REDIS_ENABLED=true \
    --dry-run=client -o yaml | kubectl --context "$CTX" -n "$NS" apply -f - 2>&1
  echo "--- start single redis, stop cluster/sentinel/ha ---"
  kubectl --context "$CTX" apply -f "$BASE/k8s/21-redis.yaml" >/dev/null 2>&1
  kubectl --context "$CTX" -n "$NS" scale statefulset redis-cluster --replicas=0 2>&1 || true
  kubectl --context "$CTX" -n "$NS" scale statefulset redis-ha --replicas=0 2>&1 || true
  kubectl --context "$CTX" -n "$NS" scale statefulset redis-sentinel --replicas=0 2>&1 || true
  kubectl --context "$CTX" -n "$NS" scale deploy car-monit-redis --replicas=1 2>&1
  kubectl --context "$CTX" -n "$NS" rollout status deploy/car-monit-redis --timeout=120s 2>&1 | tail -2
fi

echo "===== 3. kind load & apply updated app manifests ====="
for img in car-monit/api:jib-cb69a3ff car-monit/flink-tools:kind-ha; do
  if ! docker image inspect "$img" >/dev/null 2>&1; then echo "MISSING host image $img"; exit 1; fi
  kind load docker-image "$img" --name cilium-lab 2>&1 | tail -1
done
tr -d '\r' < "$BASE/k8s/10-api.yaml" | sed 's/^  replicas: 2$/  replicas: 1/' | kubectl --context "$CTX" apply -f - >/dev/null 2>&1
tr -d '\r' < "$BASE/k8s/11-backend.yaml" | sed 's/^  replicas: 2$/  replicas: 1/' | kubectl --context "$CTX" apply -f - >/dev/null 2>&1
kubectl --context "$CTX" apply -f "$BASE/k8s/40-flink-job.yaml" >/dev/null 2>&1

echo "===== 4. rollout restart apps (pick up configmap) ====="
for d in car-monit-api car-monit-backend car-monit-flink-job; do
  kubectl --context "$CTX" -n "$NS" rollout restart "deploy/$d" >/dev/null 2>&1
done
for d in car-monit-api car-monit-backend car-monit-flink-job; do
  echo "--- $d"
  kubectl --context "$CTX" -n "$NS" rollout status "deploy/$d" --timeout=240s 2>&1 | tail -1
done

echo "===== 5. verify pods & env ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'redis|car-monit-api|car-monit-backend|car-monit-flink-job'
echo "--- configmap keys ---"
kubectl --context "$CTX" -n "$NS" get cm redis-client-config -o jsonpath='{range $k,$v := .data}{$k}={$v}{"\n"}{end}' 2>&1 | sed 's/^\(.*_PASSWORD=\).*/\1***/'

echo "===== 6. functional probes ====="
sleep 6
echo -n "backend_captcha="; curl -s -m 10 -o /tmp/sw_cap.json -w '%{http_code}\n' http://127.0.0.1:19989/captchaImage
UUID=$(python3 -c "import json;print(json.load(open('/tmp/sw_cap.json')).get('uuid',''))" 2>/dev/null)
if [ "$MODE" = "cluster" ]; then
  RAW=$(kubectl --context "$CTX" -n "$NS" exec redis-cluster-0 -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --raw GET captcha_codes:$UUID" 2>/dev/null | tr -d '\r')
else
  RAW=$(kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- sh -c "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --raw GET captcha_codes:$UUID" 2>/dev/null | tr -d '\r')
fi
CODE=$(echo "$RAW" | tr -d '"')
echo "captcha_from_$MODE=[$CODE]"
echo -n "backend_login="; curl -s -m 10 -H 'Content-Type: application/json' -X POST http://127.0.0.1:19989/login -d "{\"username\":\"admin\",\"password\":\"Admin@12345\",\"code\":\"$CODE\",\"uuid\":\"$UUID\",\"rememberMe\":false}" | head -c 90; echo
INT_TOKEN=$(grep -E '^TRAFFIC_INTERNAL_TOKEN=' "$ENV_FILE" | head -1 | cut -d= -f2-)
echo -n "api_fitting="; curl -s -m 12 -H "X-Internal-Token: $INT_TOKEN" "http://127.0.0.1:19902/api/v1/internal/base/fitting/list?pageNum=1&pageSize=5" | head -c 90; echo
echo -n "front="; curl -s -m 8 -o /dev/null -w '%{http_code}\n' http://127.0.0.1:18080/
echo "--- flink-job redis errors (if any) ---"
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-job --tail=120 2>&1 | grep -aiE 'redis|Exception|ERROR' | grep -avE 'GET_TELEMETRY|UnsupportedVersion' | tail -5 || true
echo "===== switch to $MODE done ====="
