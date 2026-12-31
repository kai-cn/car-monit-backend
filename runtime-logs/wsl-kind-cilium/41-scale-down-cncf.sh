#!/usr/bin/env bash
# @description 为在 12GB WSL 内跑通 car-monit 全栈，临时将 CNCF 观测/策略组件缩容到 0（记录原副本数，测试后可恢复）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/41-scale-down-cncf.sh
# @dependencies kind 集群运行中
set -u
CTX=kind-cilium-lab
REC=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/cncf-replicas.before
: > "$REC"
echo "== record & scale deployments =="
for ns in argocd kyverno monitoring keda; do
  for d in $(kubectl --context "$CTX" -n "$ns" get deploy -o name 2>/dev/null); do
    cur=$(kubectl --context "$CTX" -n "$ns" get "$d" -o jsonpath='{.spec.replicas}')
    echo "$ns|$d|$cur" >> "$REC"
    kubectl --context "$CTX" -n "$ns" scale "$d" --replicas=0 >/dev/null 2>&1 || true
  done
  for s in $(kubectl --context "$CTX" -n "$ns" get statefulset -o name 2>/dev/null); do
    cur=$(kubectl --context "$CTX" -n "$ns" get "$s" -o jsonpath='{.spec.replicas}')
    echo "$ns|$s|$cur" >> "$REC"
    kubectl --context "$CTX" -n "$ns" scale "$s" --replicas=0 >/dev/null 2>&1 || true
  done
  for ds in $(kubectl --context "$CTX" -n "$ns" get daemonset -o name 2>/dev/null | grep -vE 'cilium'); do
    # DaemonSet 用 selector patch 缩容到只匹配不存在标签（保留对象，方便恢复）
    echo "$ns|$ds|daemonset" >> "$REC"
  done
done
# DaemonSet（otel/node-exporter）改用节点选择器禁忌：记录后加 nodeSelector 不匹配标签使其 pod 退出
for spec in "monitoring|daemonset/otel-collector-opentelemetry-collector-agent" "monitoring|daemonset/kps-prometheus-node-exporter"; do
  ns=${spec%%|*}; ds=${spec#*|}
  kubectl --context "$CTX" -n "$ns" get ds "${ds#daemonset/}" >/dev/null 2>&1 || continue
  kubectl --context "$CTX" -n "$ns" patch "$ds" --type=merge -p '{"spec":{"template":{"spec":{"nodeSelector":{"car-monit-deploy/disabled":"true"}}}}}' >/dev/null 2>&1 || true
done
echo "== recorded =="
cat "$REC"
echo
echo "== remaining running pods outside car-monit/kube-system =="
kubectl --context "$CTX" get pods -A --field-selector=status.phase=Running --no-headers | grep -vE '^(kube-system|car-monit|local-path)' | head -10 || true
free -h
