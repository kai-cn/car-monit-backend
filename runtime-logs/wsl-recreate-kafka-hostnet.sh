#!/usr/bin/env bash
# @description 重建 Kafka 4.0 容器：改用 host 网络并把 advertised.listeners 固定为
#              127.0.0.1:9092，避免 bridge 网关 IP（172.18.0.1）漂移导致客户端拿到失效地址；
#              WSL 镜像网络下 host 网络端口可直接被 Windows localhost 访问。
#              数据目录复用原 named volume（/var/lib/kafka/data），不丢消息。
# @author Tencent Hunyuan Hy
# @date 2026-12-01 10:08:00
# @usage bash runtime-logs/wsl-recreate-kafka-hostnet.sh
# @dependencies docker；原 kafka4.0 容器的 named volume
# @sideEffect 停止并删除旧 kafka4.0，以 host 网络重建；复用原数据卷。

set -euo pipefail

echo '[1/5] 读取原数据卷'
DATA_VOL=$(docker inspect kafka4.0 -f '{{range .Mounts}}{{if eq .Destination "/var/lib/kafka/data"}}{{.Name}}{{end}}{{end}}' 2>/dev/null)
SECRET_VOL=$(docker inspect kafka4.0 -f '{{range .Mounts}}{{if eq .Destination "/etc/kafka/secrets"}}{{.Name}}{{end}}{{end}}' 2>/dev/null)
echo "  data=$DATA_VOL secrets=$SECRET_VOL"

echo '[2/5] 停止并删除旧容器'
docker stop kafka4.0 2>/dev/null || true
docker rm kafka4.0 2>/dev/null || true

echo '[3/5] 重建（host 网络，advertised=127.0.0.1:9092）'
docker run -d --name kafka4.0 --network host \
  -v "${DATA_VOL}:/var/lib/kafka/data" \
  -v "${SECRET_VOL}:/etc/kafka/secrets" \
  -e KAFKA_NODE_ID=1 \
  -e KAFKA_PROCESS_ROLES=broker,controller \
  -e KAFKA_CONTROLLER_QUORUM_VOTERS='1@127.0.0.1:9093' \
  -e KAFKA_LISTENERS='PLAINTEXT://0.0.0.0:9092,CONTROLLER://0.0.0.0:9093' \
  -e KAFKA_ADVERTISED_LISTENERS='PLAINTEXT://127.0.0.1:9092' \
  -e KAFKA_CONTROLLER_LISTENER_NAMES=CONTROLLER \
  -e KAFKA_LISTENER_SECURITY_PROTOCOL_MAP='CONTROLLER:PLAINTEXT,PLAINTEXT:PLAINTEXT' \
  -e KAFKA_INTER_BROKER_LISTENER_NAME=PLAINTEXT \
  -e KAFKA_OFFSETS_TOPIC_REPLICATION_FACTOR=1 \
  -e KAFKA_TRANSACTION_STATE_LOG_REPLICATION_FACTOR=1 \
  -e KAFKA_TRANSACTION_STATE_LOG_MIN_ISR=1 \
  -e KAFKA_AUTO_CREATE_TOPICS_ENABLE=true \
  -e KAFKA_AUTO_FORMAT=true \
  -e KAFKA_HEAP_OPTS='-Xmx256m -Xms256m' \
  apache/kafka:4.0.0

echo '[4/5] 等待 broker 就绪'
for i in $(seq 1 20); do
  if timeout 2 bash -c '</dev/tcp/127.0.0.1/9092' >/dev/null 2>&1; then
    echo '  Kafka ready'; break
  fi
  sleep 3
done

echo '[5/5] 验证 topic 列表'
docker exec kafka4.0 /opt/kafka/bin/kafka-topics.sh --bootstrap-server 127.0.0.1:9092 --list 2>&1 | head -10
echo '[done] Kafka: host 网络 9092，数据卷复用，Windows localhost:9092 可达'
