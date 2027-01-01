#!/usr/bin/env bash
# @description WSL 强杀后大量 Pod 卡 Unknown/CrashLoop：删除卡死 Pod 由控制器重建，等待集群恢复
# @author Tencent Hunyuan Hy
# @date 2027-01-01 07:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/57-recover-stuck-pods.sh
set -u
CTX=kind-cilium-lab
echo "== delete Unknown pods =="
kubectl --context "$CTX" get pods -A --field-selector=status.phase=Unknown --no-headers | awk '{print $1" "$2}' | while read -r ns p; do
  kubectl --context "$CTX" -n "$ns" delete pod "$p" --force --grace-period=0 >/dev/null 2>&1 && echo "deleted $ns/$p"
done
echo "== delete crashlooping cilium-operator =="
kubectl --context "$CTX" -n kube-system delete pod -l io.cilium.k8s.namespace-labels=kube-system,app.kubernetes.io/name=cilium-operator --force --grace-period=0 >/dev/null 2>&1 || \
  kubectl --context "$CTX" -n kube-system delete pod -l app.kubernetes.io/name=cilium-operator --force --grace-period=0 >/dev/null 2>&1 || true

for i in $(seq 1 40); do
  notready=$(kubectl --context "$CTX" get pods -A --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  echo "[poll $i] non-ready pods=$notready"
  if [ "$notready" -le 2 ]; then break; fi
  sleep 12
done
echo
echo "== remaining non-ready =="
kubectl --context "$CTX" get pods -A --no-headers | grep -vE 'Running|Completed' | head -10
echo
echo "== car-monit pods =="
kubectl --context "$CTX" -n car-monit get pods -o wide --no-headers | awk '{printf "%s %s %s %s\n",$1,$2,$3,$7}'
echo
echo "== ES docs =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/_cat/indices?h=index,docs.count'" 2>&1 | head -5
echo "== PG trails =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select count(*) from jl_data01.zdata_trail_fitting"
echo "== Kafka end offsets (sum) =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server car-monit-kafka:9092 --topic device-raw-data --time latest 2>/dev/null | awk -F: '{s+=$3} END{print s}'
free -h
