#!/usr/bin/env bash
# @description 升级 kps 关闭 Grafana 预装插件下载，并验证 Prometheus/Grafana 就绪与 NodePort 访问
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10h-upgrade-kps.sh
# @dependencies 10f 已安装 kps
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
CHART=/tmp/kube-prometheus-stack-97.2.0.tgz
[ -f "$CHART" ] || helm pull prometheus-community/kube-prometheus-stack --version 97.2.0 -d /tmp >/dev/null

helm upgrade kps "$CHART" --kube-context "$CTX" --version 97.2.0 -n monitoring -f "$BASE/kps-values.yaml" --timeout 8m

echo "== wait workloads =="
for d in kps-kube-prometheus-stack-operator kps-grafana kps-kube-state-metrics; do
  kubectl --context "$CTX" -n monitoring rollout status deployment/$d --timeout=300s
done
kubectl --context "$CTX" -n monitoring rollout status ds/kps-prometheus-node-exporter --timeout=300s
kubectl --context "$CTX" -n monitoring rollout status statefulset/prometheus-kps-kube-prometheus-stack-prometheus --timeout=300s

echo
echo "== pods & svc =="
kubectl --context "$CTX" -n monitoring get pods -o wide
kubectl --context "$CTX" -n monitoring get svc kps-grafana
echo
echo "== grafana NodePort probe (WSL) =="
curl -sS -m 10 -o /dev/null -w 'localhost:30080 => HTTP %{http_code}\n' http://localhost:30080/login || true
echo
echo "== prometheus targets probe (port-forward) =="
kubectl --context "$CTX" -n monitoring port-forward svc/prometheus-operated 9090:9090 >/tmp/pf-prom.log 2>&1 &
PF_PID=$!
sleep 3
curl -sS -m 10 http://localhost:9090/-/ready; echo
curl -sS -m 10 'http://localhost:9090/api/v1/query?query=up' | head -c 300; echo
kill $PF_PID 2>/dev/null || true
free -h
