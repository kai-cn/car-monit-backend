#!/usr/bin/env bash
# @description 3master+3worker Kind 高可用集群重建流水线（cilium-ha）：导出数据 -> 删除旧 cilium-lab -> 创建 6 节点 HA 集群 -> Cilium/入口层/Longhorn/CNPG(恢复 traffic)/Redis/Kafka/ES/Flink/应用 -> 批次收敛 -> 验证。默认 dry-run，EXECUTE=1 才执行破坏性步骤
# @author Tencent Hunyuan Hy
# @date 2027-01-02 23:00:00
# @usage bash 193-redeploy-kind-ha.sh            # 打印执行计划（dry-run）
#         EXECUTE=1 bash 193-redeploy-kind-ha.sh # 真正执行（删除旧集群！先跑 192 导出数据）
# @dependencies kind-config-ha.yaml、192 导出件、helm、kind、docker、cilium CLI、175/177/172/179/185/186/187 脚本、74-pg-ha.sh（CNPG operator/Secret 注入）、/srv/env/wsl-prod.env
set -uo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OLD_CLUSTER="${OLD_CLUSTER:-cilium-lab}"
NEW_CLUSTER="${NEW_CLUSTER:-cilium-ha}"
NEW_CTX="kind-${NEW_CLUSTER}"
NODE_IMAGE="${NODE_IMAGE:-kindest/node:v1.32.2}"
MIG=/srv/car-monit/migrate/latest
EXECUTE="${EXECUTE:-0}"

plan() { echo "[PLAN] $*"; }
gate() {
  if [ "$EXECUTE" != "1" ]; then
    echo "[DRY-RUN] 跳过破坏性/重步骤：$*（EXECUTE=1 才执行）"
    return 1
  fi
  return 0
}

echo "================ 0. 前置检查 ================"
AVAIL=$(free -m | awk '/^Mem:/{print $7}')
plan "内存 available=${AVAIL}Mi（建议 >=2600Mi；6 节点较现网约 +1.5~2GiB）"
plan "导出件检查：$MIG"
ls -lh "$MIG" 2>/dev/null | head -12 || plan "  (无导出件，请先跑 192-export-cluster-data.sh)"
for f in kind-config-ha.yaml 192-export-cluster-data.sh 175-install-longhorn.sh 172-entry-gateway-layer.sh 179-car-monit-batch.sh; do
  [ -f "$SCRIPT_DIR/$f" ] || { echo "ERROR: 缺少 $f"; exit 1; }
done
CNPG_OP_SCRIPT="$SCRIPT_DIR/74-pg-ha.sh"
[ -f "$CNPG_OP_SCRIPT" ] && plan "CNPG operator/Secret 注入脚本：74-pg-ha.sh" || plan "WARN: 74-pg-ha.sh 不存在，需手工安装 CNPG operator 与 car-monit-pg-ha-superuser Secret"

if [ "$EXECUTE" != "1" ]; then
  cat <<'EOF'
================ 执行计划（dry-run）================
A. 数据导出确认（192 已产出 /srv/car-monit/migrate/latest）
B. kind delete cluster --name cilium-lab            # 破坏性：旧集群所有资源消失
C. kind create cluster --name cilium-ha --image kindest/node:v1.32.2 --config kind-config-ha.yaml
D. 移除 3 个 control-plane 污点 -> Cilium 安装(04 参数) -> gatewayAPI 升级 + ds/cilium 重启
E. 172 入口层（CRD/cert-manager/CA/Gateway/HTTPRoute/NodePort/验证，CTX=kind-cilium-ha）
F. 175 Longhorn（CTX/CLUSTER_NAME=cilium-ha，含 177 变通层与镜像预加载）
G. 74-pg-ha.sh（operator + superuser Secret）-> apply 70-cnpg.yaml（1 实例/Longhorn/128MB）-> 恢复 traffic dump
H. apply 21c redis / 22a kafka / 23a es / 40a flink / 10,11,24 应用 / 41a,42 / 50 lakehouse / 60-ha PDB ->LimitRange(194) -> 136 meet -> 185 quota -> 179 batch-small（Kafka 经 144 single 切至单 voter 部署 car-monit-kafka=1）-> 重建 iceberg 角色/库 -> 重建单节点 traffic.raw.v1
I. 187 证据 + 186 验证（CTX=kind-cilium-ha）
J. etcd 备份自动化切换到新集群（190 重装，Environment=CLUSTER_NAME=cilium-ha）
注意：Redis 为空库重建（缓存可重建）；ES 为空索引；Kafka 单节点与 3-voter StatefulSet 是两套独立部署，topic 由脚本重建；Flink 作业需重新提交。
====================================================
EOF
  exit 0
fi

echo "================ A. 数据导出确认 ================"
DUMP=$(ls -1t "$MIG"/traffic-*.dump 2>/dev/null | head -1)
[ -n "$DUMP" ] || { echo "ERROR: 未找到 traffic dump，请先跑 192-export-cluster-data.sh" >&2; exit 1; }
echo "使用 dump: $DUMP"

echo "================ B. 删除旧集群 $OLD_CLUSTER ================"
kind delete cluster --name "$OLD_CLUSTER"

echo "================ C. 创建 HA 集群 $NEW_CLUSTER ================"
kind create cluster --name "$NEW_CLUSTER" --image "$NODE_IMAGE" --config "$SCRIPT_DIR/kind-config-ha.yaml"
export KUBECONFIG="${HOME}/.kube/config"
KUBECTL=(kubectl --context "$NEW_CTX")
for i in $(seq 1 60); do
  r=$(kubectl --context "$NEW_CTX" get nodes --no-headers 2>/dev/null | awk '$2=="Ready"{c++}END{print c+0}')
  echo "poll $i ready nodes=$r/6"
  [ "$r" = "6" ] && break
  sleep 5
done
for cp in 1 2 3; do
  node="${NEW_CLUSTER}-control-plane"
  [ "$cp" = "2" ] && node="${NEW_CLUSTER}-control-plane2"
  [ "$cp" = "3" ] && node="${NEW_CLUSTER}-control-plane3"
  kubectl --context "$NEW_CTX" taint nodes "$node" node-role.kubernetes.io/control-plane:NoSchedule- 2>/dev/null || true
done
kubectl --context "$NEW_CTX" get nodes -o wide

echo "================ D. Cilium + 入口层 ================"
CTRL_IP=$(docker inspect -f '{{(index .NetworkSettings.Networks "kind").IPAddress}}' "${NEW_CLUSTER}-control-plane")
helm repo add cilium https://helm.cilium.io/ >/dev/null 2>&1 || true
helm repo update cilium >/dev/null
helm install cilium cilium/cilium --kube-context "$NEW_CTX" --version 1.20.6 \
  --namespace kube-system \
  --set kubeProxyReplacement=true \
  --set ipam.operator.clusterPoolIPv4PodCIDRList="10.42.0.0/16" \
  --set k8sServiceHost="$CTRL_IP" \
  --set k8sServicePort=6443 \
  --set operator.replicas=1 \
  --set hubble.relay.enabled=false \
  --set hubble.ui.enabled=false
kubectl --context "$NEW_CTX" -n kube-system rollout status ds/cilium --timeout=420s
kubectl --context "$NEW_CTX" -n kube-system rollout status deploy/cilium-operator --timeout=420s
CTX="$NEW_CTX" CLUSTER_NAME="$NEW_CLUSTER" bash "$SCRIPT_DIR/172-entry-gateway-layer.sh"

echo "================ F. Longhorn ================"
CTX="$NEW_CTX" CLUSTER_NAME="$NEW_CLUSTER" bash "$SCRIPT_DIR/175-install-longhorn.sh"

echo "================ G. CNPG + 数据恢复 ================"
if [ -f "$CNPG_OP_SCRIPT" ]; then
  CTX="$NEW_CTX" bash "$CNPG_OP_SCRIPT"
else
  echo "WARN: 手工安装 CNPG operator 与 superuser Secret 后重跑本脚本（会跳过已存在资源）" >&2
fi
kubectl --context "$NEW_CTX" -n car-monit apply -f "$SCRIPT_DIR/k8s/70-cnpg.yaml"
for i in $(seq 1 90); do
  ready=$(kubectl --context "$NEW_CTX" -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.status.readyInstances}' 2>/dev/null || echo 0)
  echo "poll $i cnpg ready=$ready"
  [ "$ready" = "1" ] && break
  sleep 5
done
PG_POD=$(kubectl --context "$NEW_CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o jsonpath='{.items[0].metadata.name}')
# 全局对象（roles）先行，再恢复 traffic（custom dump 无 CREATE DATABASE，用 initdb 的 traffic 库）
kubectl --context "$NEW_CTX" -n car-monit exec -i "$PG_POD" -c postgres -- psql -U postgres -d postgres \
  < "$(ls -1t "$MIG"/globals-*.sql | head -1)" || true
kubectl --context "$NEW_CTX" -n car-monit exec -i "$PG_POD" -c postgres -- pg_restore -U postgres -d traffic --no-owner --no-privileges \
  < "$DUMP"
kubectl --context "$NEW_CTX" -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -d traffic -Atc \
  "SELECT 'ALTER TABLE public.' || quote_ident(tablename) || ' OWNER TO app;' FROM pg_tables WHERE schemaname='public' AND tableowner <> 'app'" \
  > /tmp/reown.sql
[ -s /tmp/reown.sql ] && kubectl --context "$NEW_CTX" -n car-monit exec -i "$PG_POD" -c postgres -- psql -U postgres -d traffic < /tmp/reown.sql

echo "================ H. 基础设施与应用 ================"
WORK=$(mktemp -d)
cp -r "$SCRIPT_DIR/k8s" "$WORK/k8s"
# NOTE: 40a 等 manifests 中的 nodeSelector 指向旧 worker 名，统一替换为新 worker 名
grep -rl 'cilium-lab-worker' "$WORK/k8s" 2>/dev/null | xargs -r sed -i "s/cilium-lab-worker/${NEW_CLUSTER}-worker/g"
for f in 21c-redis-cluster.yaml 22a-kafka-ha.yaml 23a-es-ha.yaml 40a-flink-ha.yaml 10-api.yaml 11-backend.yaml 24-front.yaml 41a-flink-cdc-ha.yaml 42-flink-search-sync.yaml 50-lakehouse-common.yaml 50-lakehouse-ha.yaml 60-ha.yaml; do
  [ -f "$WORK/k8s/$f" ] && kubectl --context "$NEW_CTX" -n car-monit apply -f "$WORK/k8s/$f" || true
done
kubectl --context "$NEW_CTX" -n lakehouse apply -f "$WORK/k8s/50-lakehouse-common.yaml" 2>/dev/null || true
kubectl --context "$NEW_CTX" -n lakehouse apply -f "$WORK/k8s/50-lakehouse-ha.yaml" 2>/dev/null || true
# NOTE: ResourceQuota 会连 initContainer（如 pvc-chown）一起统计，必须先加 LimitRange 默认值兜底（194）
CTX="$NEW_CTX" bash "$SCRIPT_DIR/194-fix-quota-limitrange.sh" >/dev/null 2>&1 || {
  cat <<EOF | "${KUBECTL[@]}" apply -f - >/dev/null
apiVersion: v1
kind: LimitRange
metadata: {name: car-monit-defaults, namespace: car-monit}
spec: {limits: [{type: Container, defaultRequest: {cpu: 25m, memory: 64Mi}, default: {cpu: 250m, memory: 256Mi}}]}
---
apiVersion: v1
kind: LimitRange
metadata: {name: lakehouse-defaults, namespace: lakehouse}
spec: {limits: [{type: Container, defaultRequest: {cpu: 25m, memory: 64Mi}, default: {cpu: 250m, memory: 256Mi}}]}
EOF
}
# Redis Cluster meet 修复（136 使用 CTX 环境）
CTX="$NEW_CTX" bash "$SCRIPT_DIR/136-repair-cluster-meet.sh" || true
CTX="$NEW_CTX" bash "$SCRIPT_DIR/185-apply-resource-quota.sh" || true
CTX="$NEW_CTX" bash "$SCRIPT_DIR/179-car-monit-batch.sh" batch-small || true
# NOTE: traffic dump 不含 iceberg 库/角色，需按 lakehouse-catalog-db Secret 重建，否则 iceberg-rest 报密码认证失败
DB_USER=$("${KUBECTL[@]}" -n lakehouse get secret lakehouse-catalog-db -o jsonpath='{.data.username}' 2>/dev/null | base64 -d)
DB_PASS=$("${KUBECTL[@]}" -n lakehouse get secret lakehouse-catalog-db -o jsonpath='{.data.password}' 2>/dev/null | base64 -d)
if [ -n "${DB_USER:-}" ]; then
  "${KUBECTL[@]}" -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -d postgres -v ON_ERROR_STOP=1 \
    -c "DO \$\$ BEGIN IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = '$DB_USER') THEN CREATE ROLE $DB_USER LOGIN; END IF; END \$\$;" || true
  "${KUBECTL[@]}" -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -d postgres -v ON_ERROR_STOP=1 \
    -c "ALTER ROLE $DB_USER WITH LOGIN PASSWORD '$DB_PASS';" || true
  "${KUBECTL[@]}" -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -d postgres -tAc \
    "SELECT 'CREATE DATABASE iceberg OWNER $DB_USER' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname='iceberg')" \
    | { read -r sql || true; if [ -n "${sql:-}" ]; then "${KUBECTL[@]}" -n car-monit exec "$PG_POD" -c postgres -- psql -U postgres -d postgres -c "$sql"; fi; } || true
fi
# Kafka 单节点 topic 重建（batch-small 已切至 car-monit-kafka 单 voter 部署）
sleep 20
KAFKA_POD=$("${KUBECTL[@]}" -n car-monit get pods -l app=car-monit-kafka -o jsonpath='{.items[0].metadata.name}' 2>/dev/null || true)
[ -n "${KAFKA_POD:-}" ] && "${KUBECTL[@]}" -n car-monit exec "$KAFKA_POD" -c kafka -- /opt/kafka/bin/kafka-topics.sh \
  --bootstrap-server localhost:9092 --create --if-not-exists --topic traffic.raw.v1 \
  --partitions 6 --replication-factor 1 || true

echo "================ I. 验证与证据 ================"
CTX="$NEW_CTX" bash "$SCRIPT_DIR/187-capture-evidence.sh" || true
CTX="$NEW_CTX" bash "$SCRIPT_DIR/186-verify-small-runtime.sh" || true

echo "================ J. etcd 备份自动化切换 ================"
CLUSTER_NAME="$NEW_CLUSTER" bash "$SCRIPT_DIR/190-etcd-backup-automation.sh" || true

echo ">>> 3master+3worker HA 集群重建完成：context=$NEW_CTX；后续恢复 HA 全量用 179 restore-ha"
