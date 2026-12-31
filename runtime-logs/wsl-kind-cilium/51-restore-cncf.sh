#!/usr/bin/env bash
# @description 恢复测试期间临时缩容的 CNCF 组件（Prometheus/Grafana/Loki/OTel/Kyverno/ArgoCD/KEDA）并核对内存
# @author Tencent Hunyuan Hy
# @date 2027-01-01 06:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/51-restore-cncf.sh
# @dependencies 41 脚本记录的 cncf-replicas.before
set -u
CTX=kind-cilium-lab
REC=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/cncf-replicas.before
echo "== restore deployments/statefulsets =="
while IFS='|' read -r ns res cur; do
  [ -n "${ns:-}" ] || continue
  case "$res" in
    daemonset*)
      kubectl --context "$CTX" -n "$ns" patch "$res" --type=merge -p '{"spec":{"template":{"spec":{"nodeSelector":null}}}}' >/dev/null 2>&1 || true
      ;;
    deployment*|statefulset*)
      if [ "${cur:-0}" != "0" ]; then
        kubectl --context "$CTX" -n "$ns" scale "$res" --replicas="$cur" >/dev/null 2>&1 || true
      fi
      ;;
  esac
done < "$REC"
# 兜底：之前因 -o name 带 deployment.apps 前缀未被匹配的，直接按命名空间恢复常规组件
for spec in \
  "argocd|deploy/argocd-server" "argocd|deploy/argocd-repo-server" "argocd|deploy/argocd-dex-server" "argocd|deploy/argocd-notifications-controller" "argocd|deploy/argocd-applicationset-controller" "argocd|deploy/argocd-redis" "argocd|sts/argocd-application-controller" \
  "kyverno|deploy/kyverno-admission-controller" "kyverno|deploy/kyverno-background-controller" "kyverno|deploy/kyverno-cleanup-controller" "kyverno|deploy/kyverno-reports-controller" \
  "monitoring|deploy/kps-grafana" "monitoring|deploy/kps-kube-prometheus-stack-operator" "monitoring|deploy/kps-kube-state-metrics" "monitoring|sts/prometheus-kps-kube-prometheus-stack-prometheus" "monitoring|sts/loki" \
  "keda|deploy/keda-operator" "keda|deploy/keda-operator-metrics-apiserver" "keda|deploy/keda-admission-webhooks"; do
  ns=${spec%%|*}; obj=${spec#*|}
  kubectl --context "$CTX" -n "$ns" scale "$obj" --replicas=1 >/dev/null 2>&1 || true
done
kubectl --context "$CTX" -n monitoring patch ds/otel-collector-opentelemetry-collector-agent --type=merge -p '{"spec":{"template":{"spec":{"nodeSelector":null}}}}' >/dev/null 2>&1 || true
kubectl --context "$CTX" -n monitoring patch ds/kps-prometheus-node-exporter --type=merge -p '{"spec":{"template":{"spec":{"nodeSelector":null}}}}' >/dev/null 2>&1 || true
echo "waiting for pods..."
sleep 50
kubectl --context "$CTX" get pods -A --field-selector=status.phase=Running --no-headers | awk '{print $1}' | sort | uniq -c
echo
echo "== car-monit pods =="
kubectl --context "$CTX" -n car-monit get pods -o wide --no-headers | awk '{print $1,$2,$3}'
echo
free -h
