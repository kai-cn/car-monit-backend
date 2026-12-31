#!/usr/bin/env bash
# @description 诊断 OTel Collector DaemonSet 未全部就绪的原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08b-diag-otel.sh
# @dependencies 已执行 08-otel.sh
set -u
CTX=kind-cilium-lab
echo "== ds =="
kubectl --context "$CTX" -n monitoring get ds otel-collector-opentelemetry-collector-agent -o wide
echo
echo "== pods =="
kubectl --context "$CTX" -n monitoring get pods -o wide
echo
echo "== describe non-running =="
kubectl --context "$CTX" -n monitoring get pods --field-selector status.phase!=Running -o name | while read -r p; do
  echo "--- $p"
  kubectl --context "$CTX" -n monitoring describe "$p" | tail -30
done
echo
echo "== recent events =="
kubectl --context "$CTX" -n monitoring get events --sort-by=.lastTimestamp | tail -15
echo
echo "== nodes taints =="
kubectl --context "$CTX" get nodes -o jsonpath='{range .items[*]}{.metadata.name}{" taints="}{.spec.taints}{" unschedulable="}{.spec.unschedulable}{"\n"}{end}'
echo
free -h
