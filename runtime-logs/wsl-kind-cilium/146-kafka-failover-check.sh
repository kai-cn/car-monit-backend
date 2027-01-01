#!/usr/bin/env bash
# @description Kafka 单 broker 故障期间正确性复核（经存活 broker 执行）：杀掉 kafka-ha-0 后立即观察 ISR 收缩、继续写入与消费，恢复后 ISR 复原
# @author Tencent Hunyuan Hy
# @date 2027-01-02 05:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/146-kafka-failover-check.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
K=/opt/kafka/bin
SURV=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-kafka-ha -o jsonpath='{.items[1].metadata.name}')
echo "victim=kafka-ha-0 survivor=$SURV"
sx() { kubectl --context "$CTX" -n "$NS" exec "$SURV" -c kafka -- sh -c "$*" 2>&1 | tr -d '\r'; }
kubectl --context "$CTX" -n "$NS" delete pod kafka-ha-0 --force --grace-period=0 >/dev/null 2>&1
for i in 1 2 3 4 5; do
  pod=$(kubectl --context "$CTX" -n "$NS" get pod kafka-ha-0 -o jsonpath='{.status.phase}' 2>/dev/null || echo Gone)
  echo "[$i] kafka-ha-0 phase=$pod"
  sx "$K/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --describe --topic cm-ha-test 2>/dev/null | grep -E 'Partition: 0'" | cut -c1-160
  sleep 1
done
echo "--- produce+consume during broker outage (via $SURV) ---"
sx "echo cm-during-outage | $K/kafka-console-producer.sh --bootstrap-server car-monit-kafka:9092 --topic cm-ha-test --request-required-acks all" | head -2
sx "$K/kafka-console-consumer.sh --bootstrap-server car-monit-kafka:9092 --topic cm-ha-test --from-beginning --max-messages 12 --timeout-ms 12000 2>/dev/null | tail -2"
echo "--- wait kafka-ha-0 ready & ISR back to 3 ---"
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod/kafka-ha-0 --timeout=120s 2>&1 | tail -1
sleep 3
sx "$K/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --describe --topic cm-ha-test 2>/dev/null" | grep -E 'Partition' | cut -c1-160
echo "--- brokers list ---"
sx "$K/kafka-broker-api-versions.sh --bootstrap-server car-monit-kafka:9092 2>/dev/null | grep -E '\(Id: [0-9]+ rack'" | head -5
