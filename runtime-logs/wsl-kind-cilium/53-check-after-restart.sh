#!/usr/bin/env bash
# @description WSL 意外重启后核查集群恢复状态、ES/PG 数据留存情况
# @author Tencent Hunyuan Hy
# @date 2027-01-01 07:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/53-check-after-restart.sh
set -u
CTX=kind-cilium-lab
sleep 45
echo "== namespaces pod counts =="
kubectl --context "$CTX" get pods -A --no-headers | awk '{print $1}' | sort | uniq -c
echo
echo "== car-monit pods =="
kubectl --context "$CTX" -n car-monit get pods -o wide --no-headers | awk '{printf "%s %s %s %s\n",$1,$2,$3,$7}'
echo
echo "== ES indices after restart (emptyDir 数据是否丢失) =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-es -- bash -c "curl -s 'http://127.0.0.1:9200/_cat/indices?h=index,docs.count'" 2>&1 | head -5
echo
echo "== PG trail rows (PVC 数据应保留) =="
kubectl --context "$CTX" -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select count(*) from jl_data01.zdata_trail_fitting"
echo
echo "== Kafka topic offsets still retained? =="
kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- /opt/kafka/bin/kafka-run-class.sh kafka.tools.GetOffsetShell --broker-list car-monit-kafka:9092 --topic device-raw-data --time -1 2>/dev/null | head -6
echo
free -h
