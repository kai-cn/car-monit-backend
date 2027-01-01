#!/usr/bin/env bash
# @description ES 单节点/三节点集群模式切换：启停对应工作负载、滚动并切换 Service car-monit-es 选择器，等待集群/节点健康
# @author Tencent Hunyuan Hy
# @date 2027-01-02 05:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/147-es-mode.sh single|ha
set -u
MODE="${1:-}"
if [ "$MODE" != "single" ] && [ "$MODE" != "ha" ]; then echo "usage: $0 single|ha"; exit 2; fi
CTX=kind-cilium-lab
NS=car-monit
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s

echo "===== 1. load es image to all nodes ====="
kind load docker-image elasticsearch:9.5.7 --name cilium-lab 2>&1 | tail -1

if [ "$MODE" = "ha" ]; then
  echo "===== 2. start es-ha(3), stop single ====="
  kubectl --context "$CTX" apply -f "$BASE/23a-es-ha.yaml" 2>&1 | tail -3
  kubectl --context "$CTX" -n "$NS" scale deployment/car-monit-es --replicas=0 2>&1
  kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod -l app=car-monit-es-ha --timeout=300s 2>&1
  echo "--- patch service selector -> es-ha ---"
  kubectl --context "$CTX" -n "$NS" patch service car-monit-es --type=merge -p '{"spec":{"selector":{"app":"car-monit-es-ha"}}}' 2>&1
else
  echo "===== 2. start single es, stop es-ha ====="
  kubectl --context "$CTX" apply -f "$BASE/23-es.yaml" 2>&1 | grep -E 'deployment|service|configured|unchanged|created'
  kubectl --context "$CTX" -n "$NS" scale statefulset es-ha --replicas=0 2>&1 || true
  kubectl --context "$CTX" -n "$NS" scale deployment car-monit-es --replicas=1 2>&1
  kubectl --context "$CTX" -n "$NS" rollout status deployment/car-monit-es --timeout=240s 2>&1 | tail -1
  echo "--- patch service selector -> single ---"
  kubectl --context "$CTX" -n "$NS" patch service car-monit-es --type=merge -p '{"spec":{"selector":{"app":"car-monit-es"}}}' 2>&1
fi
sleep 5
echo "===== 3. wait cluster health ====="
ES_POD=$(kubectl --context "$CTX" -n "$NS" get pods -o wide --no-headers 2>/dev/null | grep -E 'es-ha-|car-monit-es-' | awk '$3=="Running"{print $1; exit}')
echo "probe pod=$ES_POD"
for i in $(seq 1 60); do
  h=$(kubectl --context "$CTX" -n "$NS" exec "$ES_POD" -c es -- curl -s -m 5 'http://127.0.0.1:9200/_cluster/health' 2>/dev/null)
  st=$(echo "$h" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('number_of_nodes'))" 2>/dev/null || echo "pending")
  echo "[$i] health=$st"
  case "$st" in
    "green 3"|"green 1") break ;;
  esac
  sleep 5
done
echo "--- pods & service endpoints ---"
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'es-ha|car-monit-es-' | grep -v Completed
kubectl --context "$CTX" -n "$NS" get endpoints car-monit-es -o wide 2>&1
