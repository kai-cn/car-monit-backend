#!/usr/bin/env bash
# @description 重启后收尾恢复：Redis meet 修复 + backend 重启；Kafka 扩回 3（单副本需单 voter 配置，暂不适用）；重建 lakehouse iceberg 角色/库（CNPG 重建时丢失）并恢复 rest/ingest/api
# @author Tencent Hunyuan Hy
# @date 2027-01-02 23:55:00
# @usage bash 195-recover-post-restart.sh
# @dependencies kubectl；Redis 6 Pod Running；CNPG healthy
set -uo pipefail
export KUBECONFIG=/root/.kube/kind-cilium-lab.conf
echo ">>> [1/4] Redis meet 修复 + backend 重启"
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/136-repair-cluster-meet.sh >/tmp/136-195.log 2>&1 || true
tail -3 /tmp/136-195.log
kubectl -n car-monit rollout restart deploy/car-monit-backend >/dev/null
kubectl -n car-monit rollout status deploy/car-monit-backend --timeout=180s || true

echo ">>> [2/4] Kafka 扩回 3 副本（保留数据；batch-small 的 Kafka=1 需单 voter 配置，后续迭代）"
kubectl -n car-monit scale sts kafka-ha --replicas=3
for i in $(seq 1 60); do
  ok=$(kubectl -n car-monit get pods -l app=car-monit-kafka-ha --no-headers 2>/dev/null | awk '$2 ~ /^1\/1/ && $3=="Running"{c++}END{print c+0}')
  echo "poll $i kafka ready=$ok"
  [ "$ok" = "3" ] && break
  sleep 5
done

echo ">>> [3/4] 重建 lakehouse iceberg 角色/库（凭据取自 lakehouse-catalog-db，不打印）"
DB_USER=$(kubectl -n lakehouse get secret lakehouse-catalog-db -o jsonpath='{.data.username}' | base64 -d)
DB_PASS=$(kubectl -n lakehouse get secret lakehouse-catalog-db -o jsonpath='{.data.password}' | base64 -d)
PG_POD=$(kubectl -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o jsonpath='{.items[0].metadata.name}')
kubectl -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -d postgres -v ON_ERROR_STOP=1 \
  -c "DO \$\$ BEGIN IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = '$DB_USER') THEN CREATE ROLE $DB_USER LOGIN; END IF; END \$\$;"
kubectl -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -d postgres -v ON_ERROR_STOP=1 \
  -c "ALTER ROLE $DB_USER WITH LOGIN PASSWORD '$DB_PASS';"
kubectl -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -d postgres -tAc \
  "SELECT 'CREATE DATABASE iceberg OWNER $DB_USER' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname='iceberg')" \
  | { read -r sql || true; if [ -n "${sql:-}" ]; then kubectl -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -d postgres -c "$sql"; else echo "database exists"; fi; }
echo "--- iceberg 角色/库状态"
kubectl -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -Atc "SELECT rolname FROM pg_roles WHERE rolname='iceberg'; SELECT datname FROM pg_database WHERE datname='iceberg';"

echo ">>> [4/4] 重启 lakehouse rest/ingest/api 并等待收敛"
kubectl -n lakehouse rollout restart deploy/lakehouse-iceberg-rest deploy/lakehouse-ingest deploy/lakehouse-api >/dev/null
kubectl -n lakehouse rollout status deploy/lakehouse-iceberg-rest --timeout=180s || true
for i in $(seq 1 50); do
  bad=$(kubectl -n lakehouse get pods --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  echo "poll $i lakehouse non-running=$bad"
  [ "$bad" = "0" ] && break
  sleep 5
done
echo ">>> 终态"
kubectl get pods -A --no-headers | grep -vE 'Running|Completed' || echo "ALL RUNNING/COMPLETED"
free -m
