#!/usr/bin/env bash
# @description 修复 ResourceQuota 拦截未声明资源的 initContainer（pvc-chown 等）：为 car-monit/lakehouse 添加 LimitRange 默认值（defaultRequest 64Mi/25m、default 256Mi/250m），等待 Redis/后端/lakehouse 恢复
# @author Tencent Hunyuan Hy
# @date 2027-01-02 23:30:00
# @usage bash 194-fix-quota-limitrange.sh
# @dependencies kubectl；185 的 ResourceQuota 已应用
set -uo pipefail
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

cat <<EOF | "${KUBECTL[@]}" apply -f -
apiVersion: v1
kind: LimitRange
metadata:
  name: car-monit-defaults
  namespace: car-monit
spec:
  limits:
    - type: Container
      defaultRequest:
        cpu: "25m"
        memory: "64Mi"
      default:
        cpu: "250m"
        memory: "256Mi"
---
apiVersion: v1
kind: LimitRange
metadata:
  name: lakehouse-defaults
  namespace: lakehouse
spec:
  limits:
    - type: Container
      defaultRequest:
        cpu: "25m"
        memory: "64Mi"
      default:
        cpu: "250m"
        memory: "256Mi"
EOF

echo ">>> 等待 Redis 6 副本就绪"
for i in $(seq 1 80); do
  ok=$("${KUBECTL[@]}" -n car-monit get pods -l app=redis-cluster --no-headers 2>/dev/null | awk '$2 ~ /^1\/1/ && $3=="Running"{c++}END{print c+0}')
  echo "poll $i redis ready=$ok"
  [ "$ok" = "6" ] && break
  sleep 5
done
"${KUBECTL[@]}" -n car-monit get pods -l app=redis-cluster -o wide
if [ "$ok" = "6" ]; then
  echo ">>> Redis Cluster meet 修复"
  bash "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/136-repair-cluster-meet.sh" >/tmp/136-194.log 2>&1 || true
  tail -3 /tmp/136-194.log
fi

echo ">>> 等待 backend 恢复"
"${KUBECTL[@]}" -n car-monit rollout restart deploy/car-monit-backend >/dev/null
"${KUBECTL[@]}" -n car-monit rollout status deploy/car-monit-backend --timeout=180s || true

echo ">>> 等待 lakehouse 收敛（rustfs->iceberg-rest->ingest 依赖顺序）"
for i in $(seq 1 60); do
  bad=$("${KUBECTL[@]}" -n lakehouse get pods --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  echo "poll $i lakehouse non-running=$bad"
  [ "$bad" = "0" ] && break
  sleep 5
done

echo ">>> 终态"
"${KUBECTL[@]}" get pods -A --no-headers | grep -vE 'Running|Completed' || echo "ALL RUNNING/COMPLETED"
free -m
