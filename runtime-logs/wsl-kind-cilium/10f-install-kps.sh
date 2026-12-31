#!/usr/bin/env bash
# @description 重试拉取 kps chart 并安装（规避 GitHub 502），等待 Prometheus/Grafana 就绪并验证 NodePort
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10f-install-kps.sh
# @dependencies 10c 已预拉并 kind load 全部镜像
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "== ensure images loaded on nodes =="
for img in docker.io/grafana/grafana:13.4.1-distroless ghcr.io/jkroepke/kube-webhook-certgen:1.11.4 quay.io/prometheus-operator/prometheus-operator:v0.96.0 quay.io/prometheus/prometheus:v3.17.0-distroless registry.k8s.io/kube-state-metrics/kube-state-metrics:v2.21.0; do
  for n in cilium-lab-worker cilium-lab-worker2; do
    docker exec "$n" crictl images 2>/dev/null | grep -q "${img#*/library/}" || true
  done
done
# 重新执行一次 kind load（幂等，已存在会快速跳过）
kind load docker-image --name cilium-lab \
  docker.io/grafana/grafana:13.4.1-distroless \
  ghcr.io/jkroepke/kube-webhook-certgen:1.11.4 \
  quay.io/kiwigrid/k8s-sidecar:2.20.1 \
  quay.io/prometheus-operator/prometheus-config-reloader:v0.96.0 \
  quay.io/prometheus-operator/prometheus-operator:v0.96.0 \
  quay.io/prometheus/node-exporter:v1.13.1-distroless \
  quay.io/prometheus/prometheus:v3.17.0-distroless \
  registry.k8s.io/kube-state-metrics/kube-state-metrics:v2.21.0 2>&1 | tail -3

echo
echo "== pull chart with retry =="
helm repo update prometheus-community >/dev/null
CHART=/tmp/kube-prometheus-stack-97.2.0.tgz
ok=0
for i in 1 2 3 4 5; do
  if helm pull prometheus-community/kube-prometheus-stack --version 97.2.0 -d /tmp >/dev/null 2>&1; then ok=1; break; fi
  echo "chart pull retry $i"; sleep 5
done
[ "$ok" = "1" ] || { echo "chart pull FAILED"; exit 1; }

echo
echo "== helm install kps =="
helm -n monitoring uninstall kps >/dev/null 2>&1 || true
kubectl --context "$CTX" -n monitoring delete job kps-kube-prometheus-stack-admission-create --ignore-not-found >/dev/null 2>&1 || true
helm install kps "$CHART" --kube-context "$CTX" --version 97.2.0 -n monitoring -f "$BASE/kps-values.yaml" --timeout 12m

echo
echo "== wait workloads =="
for d in kps-kube-prometheus-stack-operator kps-grafana kps-kube-state-metrics; do
  kubectl --context "$CTX" -n monitoring rollout status deployment/$d --timeout=420s
done
kubectl --context "$CTX" -n monitoring rollout status ds/kps-prometheus-node-exporter --timeout=300s
kubectl --context "$CTX" -n monitoring rollout status statefulset/prometheus-kps-kube-prometheus-stack-prometheus --timeout=420s

echo
echo "== pods & svc =="
kubectl --context "$CTX" -n monitoring get pods -o wide
kubectl --context "$CTX" -n monitoring get svc kps-grafana
echo
echo "== grafana NodePort probe =="
curl -sS -m 10 -o /dev/null -w 'localhost:30080 => HTTP %{http_code}\n' http://localhost:30080/login || true
free -h
