#!/usr/bin/env bash
# @description IP 修复后再次等待全集群恢复并核查数据
# @author Tencent Hunyuan Hy
# @date 2027-01-01 09:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/60-wait-recovery2.sh
set -u
CTX=kind-cilium-lab
for i in $(seq 1 30); do
  notready=$(kubectl --context "$CTX" get pods -A --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  echo "[poll $i] non-ready=$notready"
  [ "$notready" -le 1 ] && break
  sleep 12
done
echo
kubectl --context "$CTX" get pods -A --no-headers | grep -vE 'Running|Completed' | head -8
echo
echo "== car-monit =="
kubectl --context "$CTX" -n car-monit get pods -o wide --no-headers | awk '{printf "%s %s %s %s\n",$1,$2,$3,$7}'
echo
echo "== ES docs =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/_cat/indices?h=index,docs.count'" 2>&1 | head -5
echo "== PG trails =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select count(*) from jl_data01.zdata_trail_fitting" 2>&1 | head -2
echo "== Kafka end offsets (sum) =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server car-monit-kafka:9092 --topic device-raw-data --time latest 2>/dev/null | awk -F: '{s+=$3} END{print s}'
free -h
