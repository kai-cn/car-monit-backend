#!/usr/bin/env bash
# @description 在 Kind 集群 car-monit 命名空间部署全栈：PG(opt3 自动初始化)/Redis/Kafka/ES + api/backend(Jib) + front + Flink TrailPipelineJob
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/43-deploy-car-monit-fullstack.sh
# @dependencies 镜像已 kind load；/srv/env/wsl-prod.env 存在；宿主机 vm.max_map_count>=262144
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
ENV_FILE=/srv/env/wsl-prod.env

kubectl --context "$CTX" apply -f "$BASE/k8s/00-namespace.yaml"

echo "== create/update secrets =="
TMP_ENV=/dev/shm/car-monit-env.$$
trap 'rm -f "$TMP_ENV"' EXIT
cp "$ENV_FILE" "$TMP_ENV"; chmod 600 "$TMP_ENV"
kubectl --context "$CTX" -n car-monit create secret generic car-monit-env \
  --from-env-file="$TMP_ENV" --dry-run=client -o yaml | kubectl --context "$CTX" apply -f - >/dev/null
rm -f "$TMP_ENV"
PG_PW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)
[ -n "$PG_PW" ] || { echo "PG password key not found"; exit 1; }
kubectl --context "$CTX" -n car-monit create secret generic car-monit-pg-auth \
  --from-literal=POSTGRES_PASSWORD="$PG_PW" --dry-run=client -o yaml | kubectl --context "$CTX" apply -f - >/dev/null
unset PG_PW
echo "secrets ready: $(kubectl --context "$CTX" -n car-monit get secret --no-headers | awk '{print $1}' | tr '\n' ' ')"

echo
echo "== apply middleware =="
kubectl --context "$CTX" apply -f "$BASE/k8s/20-pg.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/21-redis.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/22-kafka.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/23-es.yaml"

echo "== wait middleware =="
kubectl --context "$CTX" -n car-monit rollout status statefulset/car-monit-pg18 --timeout=360s
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-redis --timeout=120s
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-kafka --timeout=300s
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-es --timeout=300s

echo
echo "== create kafka topics =="
KTOPIC="/opt/kafka/bin/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --create --if-not-exists --replication-factor 1"
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --create --if-not-exists --topic device-raw-data --partitions 4 --replication-factor 1 --config retention.ms=21600000
for t in search-sync-v2-flow search-sync-v2-fee search-sync-v2-trail traffic.raw.v1; do
  kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --create --if-not-exists --topic "$t" --partitions 4 --replication-factor 1
done
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --create --if-not-exists --topic search-sync-v2-dlq --partitions 1 --replication-factor 1
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --list

echo
echo "== verify PG opt3 init =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select 'jl_data01',count(*) from information_schema.tables where table_schema='jl_data01' union all select 'ctl',count(*) from information_schema.tables where table_schema='ctl' union all select 'carmonit',count(*) from information_schema.tables where table_schema='carmonit'; select 'section',count(*) from jl_data01.ods_szdn_section union all select 'gantry',count(*) from jl_data01.ods_szdn_gantry union all select 'toll',count(*) from jl_data01.ods_szdn_toll union all select 'code_map',count(*) from jl_data01.opt2_code_map union all select 'sys_user',count(*) from carmonit.sys_user"

echo
echo "== apply api/backend/front =="
kubectl --context "$CTX" apply -f "$BASE/k8s/10-api.yaml"
kubectl --context "$CTX" apply -f "$BASE/k8s/11-backend.yaml"
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-api --timeout=300s
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-backend --timeout=360s
kubectl --context "$CTX" apply -f "$BASE/k8s/24-front.yaml"
kubectl --context "$CTX" -n car-monit rollout status deployment/car-monit-front --timeout=180s

echo
echo "== apply Flink TrailPipelineJob =="
kubectl --context "$CTX" apply -f "$BASE/k8s/40-flink-job.yaml"
sleep 8
kubectl --context "$CTX" -n car-monit get pods -o wide
echo
kubectl --context "$CTX" -n car-monit get deploy,svc,statefulset
free -h
