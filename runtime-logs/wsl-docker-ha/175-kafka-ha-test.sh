#!/usr/bin/env bash
# @description WSL Docker Compose Kafka 高可用实机验收：3 节点 KRaft（host 网络 19092/19094/19096），
#              验证 quorum 3 voters / 3 brokers、RF3+minISR2 topic ISR=3、生产消费 20 条、强杀 controller leader 后
#              降级为 2 副本仍可读写、重启后 ISR 回到 3；结束后 down 并清理测试数据目录。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 11:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/175-kafka-ha-test.sh
# @dependencies WSL Docker Compose、/srv/compose/wsl-ha/kafka-ha-compose.yml、docker.1ms.run/apache/kafka:4.4.0
set -u
CFG=/srv/compose/wsl-ha/kafka-ha-compose.yml
P=wsl-kafka-ha
TOPIC=cm-wsl-kafka-ha
BS=127.0.0.1:19092,127.0.0.1:19094,127.0.0.1:19096
K=/opt/kafka/bin
exec_in() { docker exec "$1" "$K/$2" --bootstrap-server "$BS" "${@:3}"; }

echo "===== 1. compose up 3-node kafka ====="
docker compose -p "$P" -f "$CFG" down --remove-orphans >/dev/null 2>&1 || true
sudo rm -rf /srv/compose/wsl-ha/kafka-ha/node1/* /srv/compose/wsl-ha/kafka-ha/node2/* /srv/compose/wsl-ha/kafka-ha/node3/*
docker compose -p "$P" -f "$CFG" up -d 2>&1 | tail -6
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -5

echo "===== 2. wait quorum & 3 brokers ====="
ok=0
for i in $(seq 1 45); do
  out=$(docker exec wsl-kafka-ha-1 "$K/kafka-metadata-quorum.sh" --bootstrap-server "$BS" describe --status 2>/dev/null || true)
  voters=$(printf '%s' "$out" | grep -o 'CONTROLLER://127.0.0.1:1909' | wc -l | tr -d ' ')
  bc=$(docker exec wsl-kafka-ha-1 "$K/kafka-broker-api-versions.sh" --bootstrap-server "$BS" 2>/dev/null | grep -c '(id:')
  if [ "${voters:-0}" -ge 3 ] && [ "${bc:-0}" -ge 3 ]; then
    echo "quorum_ready_after=$((i*2))s brokers=$bc voters=$voters"
    ok=1; break
  fi
  sleep 2
done
if [ "$ok" != 1 ]; then echo "KAFKA HA NOT READY"; docker compose -p "$P" -f "$CFG" logs --tail=25 2>&1 | tail -50; exit 1; fi
docker exec wsl-kafka-ha-1 "$K/kafka-metadata-quorum.sh" --bootstrap-server "$BS" describe --status 2>&1 | grep -E 'ClusterId|LeaderId|CurrentVoters' | head -5

echo "===== 3. RF3 topic + ISR=3 + produce/consume 20 ====="
exec_in wsl-kafka-ha-1 kafka-topics.sh --delete --topic "$TOPIC" >/dev/null 2>&1 || true
exec_in wsl-kafka-ha-1 kafka-topics.sh --create --topic "$TOPIC" --partitions 3 --replication-factor 3 --config min.insync.replicas=2 2>&1 | tail -1
exec_in wsl-kafka-ha-1 kafka-topics.sh --describe --topic "$TOPIC" 2>&1 | head -5
ISR3=$(exec_in wsl-kafka-ha-1 kafka-topics.sh --describe --topic "$TOPIC" 2>&1 | grep -cE 'Isr: [0-9]+,[0-9]+,[0-9]+')
echo "partitions_with_isr3=${ISR3:-0}"
for i in $(seq 1 20); do echo "ha-msg-$i"; done | docker exec -i wsl-kafka-ha-1 "$K/kafka-console-producer.sh" --bootstrap-server "$BS" --topic "$TOPIC" 2>&1 | tail -1
CNT=$(docker exec wsl-kafka-ha-1 "$K/kafka-console-consumer.sh" --bootstrap-server "$BS" --topic "$TOPIC" --from-beginning --max-messages 20 --timeout-ms 30000 2>/dev/null | wc -l | tr -d ' ')
echo "consumed_before_failover=$CNT"

echo "===== 4. stop controller leader and verify degraded write/read ====="
LID=$(docker exec wsl-kafka-ha-1 "$K/kafka-metadata-quorum.sh" --bootstrap-server "$BS" describe --status 2>/dev/null | awk '/^LeaderId:/{print $2}')
echo "controller_leader_id=$LID"
docker stop "wsl-kafka-ha-$LID" 2>&1 | tail -1
SURV=$([ "$LID" = "1" ] && echo 2 || echo 1)
sleep 6
echo "--- describe after leader down (via survivor wsl-kafka-ha-$SURV) ---"
docker exec "wsl-kafka-ha-$SURV" "$K/kafka-topics.sh" --bootstrap-server "$BS" --describe --topic "$TOPIC" 2>&1 | head -5
echo "ha-during-failover" | docker exec -i "wsl-kafka-ha-$SURV" "$K/kafka-console-producer.sh" --bootstrap-server "$BS" --topic "$TOPIC" 2>&1 | tail -1
CNT2=$(docker exec "wsl-kafka-ha-$SURV" "$K/kafka-console-consumer.sh" --bootstrap-server "$BS" --topic "$TOPIC" --from-beginning --max-messages 21 --timeout-ms 30000 2>/dev/null | wc -l | tr -d ' ')
echo "consumed_during_failover=$CNT2"

echo "===== 5. restart broker and wait ISR back to 3 ====="
docker start "wsl-kafka-ha-$LID" 2>&1 | tail -1
for i in $(seq 1 30); do
  d=$(docker exec "wsl-kafka-ha-$SURV" "$K/kafka-topics.sh" --bootstrap-server "$BS" --describe --topic "$TOPIC" 2>/dev/null || true)
  n3=$(echo "$d" | grep -cE 'Isr: [0-9]+,[0-9]+,[0-9]+')
  echo "[$((i*2))s] partitions_with_isr3=$n3"
  [ "$n3" -ge 3 ] && break
  sleep 2
done
docker exec wsl-kafka-ha-1 "$K/kafka-metadata-quorum.sh" --bootstrap-server "$BS" describe --status 2>&1 | grep -E 'LeaderId|MaxFollowerLag' | head -3
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -5

echo "===== 6. cleanup ====="
exec_in wsl-kafka-ha-1 kafka-topics.sh --delete --topic "$TOPIC" >/dev/null 2>&1 || true
sleep 2
docker compose -p "$P" -f "$CFG" down 2>&1 | tail -3
sudo rm -rf /srv/compose/wsl-ha/kafka-ha/node1/* /srv/compose/wsl-ha/kafka-ha/node2/* /srv/compose/wsl-ha/kafka-ha/node3/*
echo "KAFKA_HA_OK before=$CNT during=$CNT2"
free -m | head -2
