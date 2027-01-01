#!/usr/bin/env bash
# @description 查看 apache/kafka:4.4.0 镜像内 CLI 路径与当前单节点 Kafka topic 列表
# @author Tencent Hunyuan Hy
# @date 2027-01-02 04:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/143-check-kafka-tools.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
echo "--- bin dirs ---"
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-kafka -- sh -c 'ls /opt/kafka/bin 2>/dev/null | head -8; echo ---; which kafka-topics.sh 2>/dev/null; ls /etc/kafka/docker 2>/dev/null' 2>&1
echo "--- topics ---"
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-kafka -- sh -c 'KAFKA_HOME=${KAFKA_HOME:-/opt/kafka}; $KAFKA_HOME/bin/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --list 2>&1 | head -20' 2>&1
echo "--- env of current kafka pod (KAFKA_/CLUSTER_ID) ---"
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-kafka -- sh -c 'env | grep -E "^(KAFKA_|CLUSTER_ID)" | sort | head -30' 2>&1
echo "--- headless FQDN resolve test inside kafka pod ---"
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-kafka -- sh -c 'getent hosts kafka-ha-0.kafka-ha-headless.car-monit.svc.cluster.local; echo rc=$?' 2>&1
