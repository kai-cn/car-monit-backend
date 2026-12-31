#!/usr/bin/env bash
# @description 安装 OpenTelemetry Collector 0.185.1（DaemonSet 模式）并验证 3 个节点各 1 个 Pod 就绪
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:12:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08-otel.sh
# @dependencies kind 集群 + Cilium、helm
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

helm repo add open-telemetry https://open-telemetry.github.io/opentelemetry-helm-charts >/dev/null 2>&1 || true
helm repo update open-telemetry >/dev/null

if helm -n monitoring status otel-collector >/dev/null 2>&1; then
  echo "otel release already exists"
else
  helm install otel-collector open-telemetry/opentelemetry-collector --kube-context "$CTX" \
    --version 0.185.1 -n monitoring --create-namespace -f "$BASE/otel-values.yaml"
fi

echo
echo "== daemonset =="
kubectl --context "$CTX" -n monitoring rollout status ds/otel-collector-opentelemetry-collector-agent --timeout=300s
kubectl --context "$CTX" -n monitoring get ds otel-collector-opentelemetry-collector-agent
kubectl --context "$CTX" -n monitoring get pods -l app.kubernetes.io/component=agent -o wide
echo
free -h
