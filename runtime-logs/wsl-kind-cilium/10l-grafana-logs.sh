#!/usr/bin/env bash
# @description 查看 Grafana 上一轮容器日志中的错误与当前部署 env/探针/资源设置
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10l-grafana-logs.sh
# @dependencies kps 已部署
set -u
CTX=kind-cilium-lab
P=$(kubectl --context "$CTX" -n monitoring get pods -l app.kubernetes.io/name=grafana --sort-by=.metadata.creationTimestamp -o name | tail -1 | cut -d/ -f2)
echo "== previous container errors =="
kubectl --context "$CTX" -n monitoring logs "$P" -c grafana --previous 2>&1 | grep -iE 'error|fatal|panic|exit|shutdown|timeout' | cut -c1-240 | tail -20
echo
echo "== deployed grafana container env/res/probes =="
kubectl --context "$CTX" -n monitoring get deploy kps-grafana -o jsonpath='{.spec.template.spec.containers[2].env[?(@.name=="GF_PLUGINS_PREINSTALL_DISABLED")].name}={.spec.template.spec.containers[2].env[?(@.name=="GF_PLUGINS_PREINSTALL_DISABLED")].value}{"\n"}'
kubectl --context "$CTX" -n monitoring get deploy kps-grafana -o jsonpath='{.spec.template.spec.containers[2].resources}{"\n"}{.spec.template.spec.containers[2].livenessProbe}{"\n"}{.spec.template.spec.containers[2].readinessProbe}{"\n"}{.spec.template.spec.containers[2].startupProbe}{"\n"}'
echo
echo "== current pod top (if metrics-server absent, skip) =="
kubectl --context "$CTX" -n monitoring describe pod "$P" | grep -A4 'Limits' | head -8
