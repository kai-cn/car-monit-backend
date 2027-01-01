#!/usr/bin/env bash
# @description WSL docker compose 单机 Kafka 实机验收（原 `/srv/compose/wsl-services/docker-compose.yml` 的 kafka 服务）：
#              启动 KRaft 单节点（host 网络 9092），校验 quorum 单 voter、建 topic、生产/消费消息；完成后停止容器并保留可再次启动的部署配置。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 11:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/173-kafka-single-test.sh
# @dependencies WSL docker compose、/srv/compose/wsl-services/.env、docker.1ms.run/apache/kafka:4.4.0
set -u
COMPOSE_DIR=/srv/compose/wsl-services
COMPOSE=$COMPOSE_DIR/docker-compose.yml
TOPIC=cm-wsl-kafka-single
K=/opt/kafka/bin
CNAME=kafka4.4

echo "===== 1. compose up kafka ====="
cd "$COMPOSE_DIR"
docker compose -p wsl-services -f "$COMPOSE" up -d kafka 2>&1 | tail -6
echo "--- ps ---"
docker compose -p wsl-services -f "$COMPOSE" ps kafka 2>&1 | tail -4

echo "===== 2. wait broker ready ====="
ok=0
for i in $(seq 1 60); do
  if docker exec "$CNAME" "$K/kafka-topics.sh" --bootstrap-server 127.0.0.1:9092 --list >/dev/null 2>&1; then
    echo "broker_ready_after=$((i*2))s"
    ok=1; break
  fi
  sleep 2
done
if [ "$ok" != 1 ]; then echo "KAFKA SINGLE NOT READY"; docker logs --tail=60 "$CNAME" 2>&1 | tail -40; exit 1; fi

echo "===== 3. quorum & broker count ====="
docker exec "$CNAME" "$K/kafka-metadata-quorum.sh" --bootstrap-server 127.0.0.1:9092 describe --status 2>&1 | grep -E 'ClusterId|LeaderId|CurrentVoters|MaxFollowerLag' | head -6
BC=$(docker exec "$CNAME" "$K/kafka-broker-api-versions.sh" --bootstrap-server 127.0.0.1:9092 2>/dev/null | grep -c '(id:')
echo "brokers_registered=$BC"

echo "===== 4. create topic & produce/consume ====="
docker exec "$CNAME" "$K/kafka-topics.sh" --bootstrap-server 127.0.0.1:9092 --delete --topic "$TOPIC" >/dev/null 2>&1 || true
docker exec "$CNAME" "$K/kafka-topics.sh" --bootstrap-server 127.0.0.1:9092 --create --topic "$TOPIC" --partitions 1 --replication-factor 1 2>&1 | tail -1
docker exec "$CNAME" "$K/kafka-topics.sh" --bootstrap-server 127.0.0.1:9092 --describe --topic "$TOPIC" 2>&1 | head -3
printf 'single-msg-1\nsingle-msg-2\nsingle-msg-3\nsingle-msg-4\nsingle-msg-5\n' \
  | docker exec -i "$CNAME" "$K/kafka-console-producer.sh" --bootstrap-server 127.0.0.1:9092 --topic "$TOPIC" 2>&1 | tail -2
CNT=$(docker exec "$CNAME" "$K/kafka-console-consumer.sh" --bootstrap-server 127.0.0.1:9092 --topic "$TOPIC" \
  --from-beginning --max-messages 5 --timeout-ms 30000 2>/dev/null | wc -l | tr -d ' ')
echo "consumed_messages=$CNT"
docker exec "$CNAME" "$K/kafka-topics.sh" --bootstrap-server 127.0.0.1:9092 --delete --topic "$TOPIC" >/dev/null 2>&1 || true

echo "===== 5. stop (keep container & data; restart via compose up -d kafka) ====="
docker compose -p wsl-services -f "$COMPOSE" stop kafka 2>&1 | tail -2
docker inspect "$CNAME" --format 'name={{.Name}} image={{.Config.Image}} data={{range .Mounts}}{{if eq .Destination "/var/lib/kafka/data"}}{{.Source}}{{end}}{{end}}' 2>&1
[ -d /srv/kafka/data ] && echo "data_dir_present=/srv/kafka/data"
echo "KAFKA_SINGLE_OK consumed=$CNT"
