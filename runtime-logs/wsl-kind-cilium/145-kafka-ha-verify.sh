#!/usr/bin/env bash
# @description Kafka 3 节点 KRaft 高可用验收：quorum/brokers、RF3 topic ISR、生产消费、强杀一个 broker 后仍可写读、Pod 回归；并验证单节点模式可切回
# @author Tencent Hunyuan Hy
# @date 2027-01-02 05:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/145-kafka-ha-verify.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
KB="kubectl --context $CTX -n $NS exec kafka-ha-0 -c kafka --"
K=/opt/kafka/bin

echo "===== 0. topology ====="
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep -E 'kafka-ha|car-monit-kafka|car-monit-flink-job|car-monit-flink-cdc' | grep -v Completed
POD0=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-kafka-ha -o jsonpath='{.items[0].metadata.name}')
$KB sh -c "$K/kafka-metadata-quorum.sh --bootstrap-server car-monit-kafka:9092 describe --status" 2>&1 | tr -d '\r' | head -12
echo "--- brokers registered ---"
$KB sh -c "$K/kafka-broker-api-versions.sh --bootstrap-server car-monit-kafka:9092 2>/dev/null | grep -c '(Id:'" 2>&1 | tr -d '\r'

echo "===== 1. create RF3 topic & produce/consume ====="
$KB sh -c "$K/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --delete --topic cm-ha-test >/dev/null 2>&1; $K/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --create --topic cm-ha-test --partitions 3 --replication-factor 3" 2>&1 | tr -d '\r'
$KB sh -c "$K/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --describe --topic cm-ha-test" 2>&1 | tr -d '\r' | head -5
$KB sh -c "for i in 1 2 3 4 5 6 7 8 9 10; do echo cm-ha-msg-\$i; done | $K/kafka-console-producer.sh --bootstrap-server car-monit-kafka:9092 --topic cm-ha-test" 2>&1 | tr -d '\r' | head -3
CNT=$($KB sh -c "$K/kafka-console-consumer.sh --bootstrap-server car-monit-kafka:9092 --topic cm-ha-test --from-beginning --max-messages 10 --timeout-ms 15000 2>/dev/null | wc -l" 2>&1 | tr -d '\r')
echo "consumed_messages=$CNT"

echo "===== 2. kill one broker pod (force) & verify HA ====="
t0=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$POD0" --force --grace-period=0 2>&1 | tail -1
# 等待剩余两个 broker 中 topic ISR >= 2
for i in $(seq 1 30); do
  isr=$($KB sh -c "$K/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --describe --topic cm-ha-test 2>/dev/null | grep -c 'Isr: 3'" 2>&1 | tr -d '\r')
  # 不能仅靠 Isr:3 判断，直接看 describe 文本
  desc=$($KB sh -c "$K/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --describe --topic cm-ha-test 2>/dev/null | grep -v Topic" 2>&1 | tr -d '\r')
  echo "[$i] $desc" | head -2
  if echo "$desc" | grep -qE 'Isr: [23]'; then break; fi
  sleep 2
done
echo "--- produce/consume while one broker down ---"
$KB sh -c "echo cm-ha-during-failover | $K/kafka-console-producer.sh --bootstrap-server car-monit-kafka:9092 --topic cm-ha-test" 2>&1 | tr -d '\r' | head -2
OUT=$($KB sh -c "$K/kafka-console-consumer.sh --bootstrap-server car-monit-kafka:9092 --topic cm-ha-test --from-beginning --max-messages 11 --timeout-ms 15000 2>/dev/null | tail -1" 2>&1 | tr -d '\r')
echo "last_message_during_failover=$OUT"
sleep 3
echo "--- after pod recreated ---"
kubectl --context "$CTX" -n "$NS" wait --for=condition=Ready pod "$POD0" --timeout=120s 2>&1 | tail -1
kubectl --context "$CTX" -n "$NS" get pods -o wide 2>&1 | grep kafka-ha

echo "===== 3. single mode switch & verify ====="
bash "$(dirname "$0")/144-kafka-mode.sh" single 2>&1 | tail -6
SPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-kafka -o jsonpath='{.items[0].metadata.name}')
kubectl --context "$CTX" -n "$NS" exec "$SPOD" -c kafka -- sh -c "$K/kafka-topics.sh --bootstrap-server car-monit-kafka:9092 --create --topic cm-single-test --partitions 1 --replication-factor 1 >/dev/null 2>&1; echo hello-single | $K/kafka-console-producer.sh --bootstrap-server car-monit-kafka:9092 --topic cm-single-test; $K/kafka-console-consumer.sh --bootstrap-server car-monit-kafka:9092 --topic cm-single-test --from-beginning --max-messages 1 --timeout-ms 10000 2>/dev/null" 2>&1 | tr -d '\r' | tail -2

echo "===== 4. switch back to HA (final state) ====="
bash "$(dirname "$0")/144-kafka-mode.sh" ha 2>&1 | tail -6
echo "--- final apps/log scan ---"
kubectl --context "$CTX" -n "$NS" get pods 2>&1 | grep -E 'kafka|flink' | grep -vE 'Completed|Error'
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-job --tail=40 2>&1 | grep -aiE 'ERROR|Exception|kafka' | grep -avE 'GET_TELEMETRY|UnsupportedVersion' | tail -5 || true
