#!/usr/bin/env bash
# @description 升级 OTel release 增加 control-plane 容忍并验证 3 个 Pod 就绪
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:12:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08j-otel-upgrade.sh
# @dependencies 08 脚本已安装 otel-collector
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
helm upgrade otel-collector open-telemetry/opentelemetry-collector --kube-context "$CTX" \
  --version 0.185.1 -n monitoring -f "$BASE/otel-values.yaml"
kubectl --context "$CTX" -n monitoring rollout status ds/otel-collector-opentelemetry-collector-agent --timeout=180s
kubectl --context "$CTX" -n monitoring get ds otel-collector-opentelemetry-collector-agent
kubectl --context "$CTX" -n monitoring get pods -l component=agent-collector -o wide
