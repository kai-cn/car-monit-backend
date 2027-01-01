#!/usr/bin/env bash
# @description Kafka 单节点/高可用（3 节点 KRaft）模式切换：启停对应工作负载并统一切换 Service car-monit-kafka 选择器
# @author Tencent Hunyuan Hy
# @date 2027-01-02 05:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/144-kafka-mode.sh single|ha
set -u
MODE="${1:-}"
if [ "$MODE" != "single" ] && [ "$MODE" != "ha" ]; then echo "usage: $0 single|ha"; exit 2; fi
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s

echo "===== 1. load kafka image to all nodes ====="
kind load docker-image apache/kafka:4.4.0 --name cilium-lab 2>&1 | tail -1

if [ "$MODE" = "ha" ]; then
  echo "===== 2. start kafka-ha (3 nodes), stop single ====="
  kubectl --context "$CTX" apply -f "$BASE/22a-kafka-ha.yaml" 2>&1 | tail -4
  kubectl --context "$CTX" -n "$NS" scale deployment/car-monit-kafka --replicas=0 2>&1
  kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod -l app=car-monit-kafka-ha --timeout=240s 2>&1
  echo "--- patch service selector -> kafka-ha ---"
  kubectl --context "$CTX" -n "$NS" patch service car-monit-kafka --type=merge -p '{"spec":{"selector":{"app":"car-monit-kafka-ha"}}}' 2>&1
else
  echo "===== 2. start single kafka, stop kafka-ha ====="
  kubectl --context "$CTX" apply -f "$BASE/22-kafka.yaml" 2>&1 | grep -E 'deployment|service|configured|unchanged|created'
  kubectl --context "$CTX" -n "$NS" scale statefulset kafka-ha --replicas=0 2>&1 || true
  kubectl --context "$CTX" -n "$NS" scale deployment car-monit-kafka --replicas=1 2>&1
  kubectl --context "$CTX" -n "$NS" rollout status deployment/car-monit-kafka --timeout=180s 2>&1 | tail -1
  echo "--- patch service selector -> single ---"
  kubectl --context "$CTX" -n "$NS" patch service car-monit-kafka --type=merge -p '{"spec":{"selector":{"app":"car-monit-kafka"}}}' 2>&1
fi
sleep 5
echo "===== 3. state ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'kafka' | grep -vE 'Completed|Error' || true
kubectl --context "$CTX" -n "$NS" get endpoints car-monit-kafka -o wide 2>&1
