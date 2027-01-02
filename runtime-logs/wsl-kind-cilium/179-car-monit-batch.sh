#!/usr/bin/env bash
# @description v2.0 按需启停编排脚本（适配 car-monit + lakehouse 实际部署）：常驻 Redis Cluster/CNPG/API/Backend/Front，验证批次对象 ES/Kafka/Flink(CDC/Search-sync/Lakehouse) 按批次切换
# @author Tencent Hunyuan Hy
# @date 2027-01-02 15:50:00
# @usage bash 179-car-monit-batch.sh {batch-es|batch-kafka|batch-flink|batch-data|restore-core|status}；安装到 /usr/local/bin/car-monit-batch.sh
# @dependencies kubectl；kubeconfig 含 kind-cilium-lab 上下文（root 自动回退 /root/.kube/kind-cilium-lab.conf）
set -euo pipefail
CTX="${CTX:-kind-cilium-lab}"
export KUBECONFIG="${KUBECONFIG:-${HOME}/.kube/config}"
if ! kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
  for conf in /root/.kube/kind-cilium-lab.conf /home/dev/.kube/config; do
    if [ -f "$conf" ] && KUBECONFIG="$conf" kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
      export KUBECONFIG="$conf"
      break
    fi
  done
fi
KUBECTL=(kubectl --context "$CTX")
NS=car-monit
LNS=lakehouse

scale_es()       { "${KUBECTL[@]}" -n "$NS" scale statefulset es-ha --replicas="$1"; }
scale_kafka()    { "${KUBECTL[@]}" -n "$NS" scale statefulset kafka-ha --replicas="$1"; }
scale_flink()    { "${KUBECTL[@]}" -n "$NS" scale deployment flink-jobmanager flink-taskmanager --replicas="$1"; }
scale_cdc()      { "${KUBECTL[@]}" -n "$NS" scale deployment car-monit-flink-cdc --replicas="$1"; }
scale_search()   { "${KUBECTL[@]}" -n "$NS" scale deployment car-monit-flink-search-sync --replicas="$1"; }
# NOTE: Lakehouse 部署在独立命名空间 lakehouse（不是 car-monit），且 RustFS 是 Lakehouse 的 S3 后端必须随批次启动
scale_lake() {
  local r="$1" rr="$2"
  "${KUBECTL[@]}" -n "$LNS" scale deployment lakehouse-api lakehouse-iceberg-rest lakehouse-ingest --replicas="$r" 2>/dev/null || true
  "${KUBECTL[@]}" -n "$LNS" scale deployment rustfs --replicas="$rr" 2>/dev/null || true
}

case "${1:-}" in
  batch-small)
    echo ">>> 小核心常驻形态：Redis 6 + CNPG 1 + API/Backend/Front 1 + Kafka 1 + Flink JM/TM 各 1 + Lakehouse(api/rest/ingest=1,rustfs=1)；ES/CDC/Search-sync=0"
    scale_es 0; scale_cdc 0; scale_search 0
    "${KUBECTL[@]}" -n "$LNS" scale deployment lakehouse-api lakehouse-iceberg-rest lakehouse-ingest --replicas=1
    "${KUBECTL[@]}" -n "$LNS" scale deployment rustfs --replicas=1
    # NOTE: 单副本 Kafka 必须用独立的单 voter 部署（22-kafka.yaml / 144 single），
    # 不能把 3-voter KRaft StatefulSet 直接缩到 1（会 UnknownHostException kafka-ha-1/2 崩溃）
    bash "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/144-kafka-mode.sh" single
    "${KUBECTL[@]}" -n "$NS" scale deployment flink-jobmanager flink-taskmanager --replicas=1
    "${KUBECTL[@]}" -n "$NS" patch cluster car-monit-pg-ha --type=json \
      -p '[{"op":"remove","path":"/spec/postgresql/synchronous"}]'
    "${KUBECTL[@]}" -n "$NS" patch cluster car-monit-pg-ha --type=merge -p '{
      "spec":{
        "instances":1,
        "postgresql":{"parameters":{"shared_buffers":"128MB"}},
        "resources":{"requests":{"memory":"256Mi"},"limits":{"memory":"512Mi"}},
        "storage":{"storageClass":"longhorn"}
      }
    }'
    ;;
  restore-ha)
    echo ">>> 恢复 HA 形态：CNPG 3 实例(同步复制) + Kafka 3 + Flink 2/2 + Lakehouse 2（ES/CDC/Search-sync 保持 0）"
    "${KUBECTL[@]}" -n "$NS" patch cluster car-monit-pg-ha --type=merge -p '{
      "spec":{
        "instances":3,
        "postgresql":{
          "parameters":{"shared_buffers":"512MB"},
          "synchronous":{"method":"any","number":1,"dataDurability":"preferred"}
        },
        "resources":{"requests":{"memory":"512Mi"},"limits":{"memory":"1024Mi"}}
      }
    }'
    bash "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/144-kafka-mode.sh" ha
    "${KUBECTL[@]}" -n "$NS" scale deployment flink-jobmanager flink-taskmanager --replicas=2
    "${KUBECTL[@]}" -n "$LNS" scale deployment lakehouse-api lakehouse-iceberg-rest lakehouse-ingest --replicas=2
    "${KUBECTL[@]}" -n "$LNS" scale deployment rustfs --replicas=1
    scale_es 0; scale_cdc 0; scale_search 0
    ;;
  batch-es)
    echo ">>> 批次 A：ES 3 副本全量运行，其余验证对象缩容"
    scale_es 3; scale_kafka 0; scale_flink 0; scale_cdc 0; scale_search 0; scale_lake 0 0
    ;;
  batch-kafka)
    echo ">>> 批次 B：Kafka 3 副本全量运行"
    scale_kafka 3; scale_es 0; scale_flink 0; scale_cdc 0; scale_search 0; scale_lake 0 0
    ;;
  batch-flink)
    echo ">>> 批次 C：Flink JM/TM 2 副本全量运行"
    scale_flink 2; scale_es 0; scale_kafka 0; scale_cdc 0; scale_search 0; scale_lake 0 0
    ;;
  batch-data)
    echo ">>> 批次 D：CDC 2 + Search-sync 1 + Lakehouse(api/iceberg-rest/ingest ×2 + rustfs 1) 全量运行"
    scale_cdc 2
    "${KUBECTL[@]}" -n "$NS" scale deployment car-monit-flink-search-sync --replicas=1
    scale_lake 2 1
    scale_es 0; scale_kafka 0; scale_flink 0
    ;;
  restore-core)
    echo ">>> 恢复核心入口（API/Backend/Front=1；不改变验证批次对象）"
    "${KUBECTL[@]}" -n "$NS" scale deployment car-monit-api car-monit-backend car-monit-front --replicas=1
    ;;
  status)
    ;;
  *)
    echo "Usage: $0 {batch-es|batch-kafka|batch-flink|batch-data|restore-core|status}" >&2
    exit 2
    ;;
esac

echo ">>> 当前工作负载副本状态"
"${KUBECTL[@]}" -n "$NS" get deploy,sts -o custom-columns='KIND:.kind,NAME:.metadata.name,DESIRED:.spec.replicas,READY:.status.readyReplicas' | grep -E 'NAME|es-ha|kafka-ha|flink-|search-sync|car-monit-api|car-monit-backend|car-monit-front|redis-cluster|pg-ha' || true
"${KUBECTL[@]}" -n "$LNS" get deploy -o custom-columns='NAME:.metadata.name,DESIRED:.spec.replicas,READY:.status.readyReplicas' 2>/dev/null || true
echo ">>> 节点资源"
"${KUBECTL[@]}" top nodes 2>/dev/null || echo "metrics-server 不可用"
