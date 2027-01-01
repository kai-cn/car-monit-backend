#!/usr/bin/env bash
# @description 等待 Cilium/Kubelet 完成恢复，直至关键 Pod 全部回到 Running/Completed
# @author Tencent Hunyuan Hy
# @date 2027-01-01 07:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/55-wait-recovery.sh
set -u
CTX=kind-cilium-lab
for i in $(seq 1 30); do
  notready=$(kubectl --context "$CTX" get pods -A --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  echo "[poll $i] non-ready pods=$notready"
  if [ "$notready" -le 2 ]; then break; fi
  sleep 15
done
echo
echo "== non-ready pods =="
kubectl --context "$CTX" get pods -A --no-headers | grep -vE 'Running|Completed' | head -10
echo
echo "== car-monit =="
kubectl --context "$CTX" -n car-monit get pods -o wide --no-headers | awk '{printf "%s %s %s %s\n",$1,$2,$3,$7}'
echo
echo "== ES indices =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/_cat/indices?h=index,docs.count'" 2>&1 | head -5
echo "== PG trails =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select count(*) from jl_data01.zdata_trail_fitting"
echo "== Kafka device-raw-data end offsets =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server car-monit-kafka:9092 --topic device-raw-data --time latest 2>/dev/null | head -6
free -h
