#!/usr/bin/env bash
# @description Kafka 单节点/高可用（3 节点 KRaft）模式切换：启停对应工作负载并统一切换 Service car-monit-kafka 选择器；single 用 22-kafka.yaml（单 voter 127.0.0.1, RF1），ha 用 22a-kafka-ha.yaml（3 voters, RF3）
# @author Tencent Hunyuan Hy
# @date 2027-01-03 00:40:00
# @usage bash 144-kafka-mode.sh single|ha（支持 CTX/CLUSTER_NAME 环境变量）
# @dependencies kind、kubectl、docker、镜像 apache/kafka:4.4.0；同目录 k8s/22-kafka.yaml、22a-kafka-ha.yaml
set -u
MODE="${1:-}"
if [ "$MODE" != "single" ] && [ "$MODE" != "ha" ]; then echo "usage: $0 single|ha"; exit 2; fi
CLUSTER_NAME="${CLUSTER_NAME:-cilium-lab}"
CTX="${CTX:-kind-${CLUSTER_NAME}}"
export KUBECONFIG="${KUBECONFIG:-${HOME}/.kube/config}"
if ! kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
  for conf in /root/.kube/kind-${CLUSTER_NAME}.conf /root/.kube/config /home/dev/.kube/config; do
    if [ -f "$conf" ] && KUBECONFIG="$conf" kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
      export KUBECONFIG="$conf"
      break
    fi
  done
fi
KUBECTL=(kubectl --context "$CTX")
NS=car-monit
BASE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/k8s"

echo "===== 1. load kafka image to all nodes ====="
kind load docker-image apache/kafka:4.4.0 --name "$CLUSTER_NAME" 2>&1 | tail -1

if [ "$MODE" = "ha" ]; then
  echo "===== 2. start kafka-ha (3 nodes), stop single ====="
  "${KUBECTL[@]}" apply -f "$BASE/22a-kafka-ha.yaml" 2>&1 | tail -4
  "${KUBECTL[@]}" -n "$NS" scale deployment/car-monit-kafka --replicas=0 2>&1
  "${KUBECTL[@]}" -n "$NS" wait --for=condition=Ready pod -l app=car-monit-kafka-ha --timeout=240s 2>&1
  echo "--- patch service selector -> kafka-ha ---"
  "${KUBECTL[@]}" -n "$NS" patch service car-monit-kafka --type=merge -p '{"spec":{"selector":{"app":"car-monit-kafka-ha"}}}' 2>&1
else
  echo "===== 2. start single kafka, stop kafka-ha ====="
  "${KUBECTL[@]}" apply -f "$BASE/22-kafka.yaml" 2>&1 | grep -E 'deployment|service|persistentvolumeclaim|configured|unchanged|created'
  "${KUBECTL[@]}" -n "$NS" scale statefulset kafka-ha --replicas=0 2>&1 || true
  "${KUBECTL[@]}" -n "$NS" scale deployment car-monit-kafka --replicas=1 2>&1
  "${KUBECTL[@]}" -n "$NS" rollout status deployment/car-monit-kafka --timeout=240s 2>&1 | tail -1
  echo "--- patch service selector -> single ---"
  "${KUBECTL[@]}" -n "$NS" patch service car-monit-kafka --type=merge -p '{"spec":{"selector":{"app":"car-monit-kafka"}}}' 2>&1
fi
sleep 5
echo "===== 3. state ====="
"${KUBECTL[@]}" -n "$NS" get pods -o wide 2>&1 | grep -E 'kafka' | grep -vE 'Completed|Error' || true
"${KUBECTL[@]}" -n "$NS" get endpoints car-monit-kafka -o wide 2>&1
