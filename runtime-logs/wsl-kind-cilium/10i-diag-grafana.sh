#!/usr/bin/env bash
# @description 诊断 Grafana 升级后仍不就绪原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:28:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10i-diag-grafana.sh
# @dependencies kps 已升级
set -u
CTX=kind-cilium-lab
kubectl --context "$CTX" -n monitoring get deploy kps-grafana -o wide
kubectl --context "$CTX" -n monitoring get pods -l app.kubernetes.io/name=grafana -o wide
P=$(kubectl --context "$CTX" -n monitoring get pods -l app.kubernetes.io/name=grafana --sort-by=.metadata.creationTimestamp -o name | tail -1 | cut -d/ -f2)
echo "--- pod $P describe"
kubectl --context "$CTX" -n monitoring describe pod "$P" | tail -35
echo "--- logs"
kubectl --context "$CTX" -n monitoring logs "$P" -c grafana --tail=30 2>&1 | tail -30
echo "--- env check"
kubectl --context "$CTX" -n monitoring get deploy kps-grafana -o jsonpath='{range .spec.template.spec.containers[0].env[*]}{.name}={.value}{"\n"}{end}' | grep -i plugin || echo "no plugin env"
