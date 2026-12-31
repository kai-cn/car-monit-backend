#!/usr/bin/env bash
# @description 全量验收：节点/Cilium/各组件状态、Grafana 数据源与 NodePort、Argo CD 健康、Prometheus 指标、内存占用
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/13-verify-all.sh
# @dependencies 全部组件已部署
set -u
CTX=kind-cilium-lab
OUT=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/final-report.txt
{
echo "===== final verification $(date '+%F %T') ====="
echo
echo "## nodes"
kubectl --context "$CTX" get nodes -o wide
echo
echo "## cilium status (stripped ansi)"
cilium --context "$CTX" status 2>&1 | sed -r 's/\x1B\[[0-9;]*[mK]//g' | head -25
echo
echo "## helm releases"
helm list -A
echo
echo "## all pods"
kubectl --context "$CTX" get pods -A -o wide
echo
echo "## non-ready pods"
kubectl --context "$CTX" get pods -A --field-selector=status.phase!=Running 2>&1 | head -10
echo
echo "## kyverno policy"
kubectl --context "$CTX" get validatingpolicy
echo
echo "## otel ds"
kubectl --context "$CTX" -n monitoring get ds otel-collector-opentelemetry-collector-agent
echo
echo "## storageclass & loki pvc"
kubectl --context "$CTX" get sc
kubectl --context "$CTX" -n monitoring get pvc
echo
echo "## grafana datasources (via NodePort 30080)"
curl -sS -m 10 -u admin:kind-lab-admin http://localhost:30080/api/datasources | head -c 600; echo
echo
echo "## ensure loki datasource exists in grafana"
if ! curl -sS -m 10 -u admin:kind-lab-admin http://localhost:30080/api/datasources | grep -q '"name":"Loki"'; then
  curl -sS -m 10 -u admin:kind-lab-admin -H 'Content-Type: application/json' \
    -X POST http://localhost:30080/api/datasources \
    -d '{"name":"Loki","type":"loki","url":"http://loki.monitoring.svc.cluster.local:3100","access":"proxy","jsonData":{}}' | head -c 300; echo
fi
curl -sS -m 10 -u admin:kind-lab-admin http://localhost:30080/api/datasources/name/Loki | head -c 300; echo
echo
echo "## prometheus up count"
kubectl --context "$CTX" -n monitoring port-forward svc/prometheus-operated 9090:9090 >/tmp/pf-prom.log 2>&1 &
PF=$!
sleep 3
curl -sS -m 10 'http://localhost:9090/api/v1/query?query=count(up==1)' ; echo
kill $PF 2>/dev/null || true
echo
echo "## argocd health via port-forward"
kubectl --context "$CTX" -n argocd port-forward svc/argocd-server 8443:443 >/tmp/pf-argo.log 2>&1 &
PA=$!
sleep 3
curl -sk -m 10 https://localhost:8443/healthz; echo
kill $PA 2>/dev/null || true
echo
echo "## memory"
free -h
echo
echo "## docker stats"
docker stats --no-stream --format '{{.Name}} {{.MemUsage}} {{.CPUPerc}}' | head -8
} 2>&1 | tee "$OUT"
